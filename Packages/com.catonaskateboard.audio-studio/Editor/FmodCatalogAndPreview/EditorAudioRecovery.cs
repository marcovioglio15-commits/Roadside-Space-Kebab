using System;
using UnityEditor;
using UnityEngine;

namespace CatOnASkateboard.AudioStudio.Editor
{
    /// <summary>Retries Unity editor audio after an output device error 60.</summary>
    [InitializeOnLoad]
    internal static class EditorAudioRecovery
    {
        #region State

        private const string attemptedKey = "CatOnASkateboard.AudioStudio.OutputRecoveryAttempted";
        private static bool pending;
        private static bool resetting;
        private static double due;

        #endregion

        #region Methods

        #region Lifecycle

        /// <summary>Listens for output errors and clears pending recovery when the editor changes state.</summary>
        static EditorAudioRecovery()
        {
            Application.logMessageReceived += Observe;
            AudioSettings.OnAudioConfigurationChanged += ConfigurationChanged;
            EditorApplication.playModeStateChanged += PlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += Cancel;
        }

        /// <summary>Matches Unity's output device messages when they contain FMOD error 60.</summary>
        /// <param name="message">Native diagnostic received from the editor console.</param>
        /// <returns>True if the message describes an output device initialization failure.</returns>
        internal static bool IsOutputFailure(string message)
        {
            // These messages come from Unity's audio backend, including projects with no FMOD Studio plugin.
            return !string.IsNullOrEmpty(message)
                && (message.StartsWith("FMOD failed to switch back to normal output", StringComparison.Ordinal)
                    || message.StartsWith("FMOD failed to initialize the output device", StringComparison.Ordinal))
                && message.Contains("Error initializing output device", StringComparison.OrdinalIgnoreCase)
                && message.Contains("(60)", StringComparison.Ordinal);
        }

        /// <summary>Schedules one retry on the editor update loop after an output failure.</summary>
        /// <param name="message">Console message.</param>
        /// <param name="trace">Stack trace supplied by Unity's log callback.</param>
        /// <param name="type">Severity reported by the native audio backend.</param>
        private static void Observe(string message, string trace, LogType type)
        {
            // Wait until after the log callback so the reset cannot run inside Unity's error handler.
            if (Application.isBatchMode || EditorApplication.isPlaying || resetting || pending
                || type is not (LogType.Error or LogType.Warning) || !IsOutputFailure(message)
                || SessionState.GetBool(attemptedKey, false))
                return;
            pending = true;
            due = EditorApplication.timeSinceStartup + 0.5d;
            EditorApplication.update += RetryPending;
        }

        /// <summary>Allows a new attempt after an actual operating-system device change.</summary>
        /// <param name="deviceChanged">True for an external device change. False for AudioSettings.Reset.</param>
        private static void ConfigurationChanged(bool deviceChanged)
        {
            // Ignore the configuration callback raised by our own reset.
            if (deviceChanged && !resetting)
                SessionState.SetBool(attemptedKey, false);
        }

        /// <summary>Cancels the retry when Play starts successfully and lets the next failure try again.</summary>
        /// <param name="state">Current editor Play Mode transition.</param>
        private static void PlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode)
                return;
            Cancel();
            SessionState.SetBool(attemptedKey, false);
        }

        /// <summary>Cancels recovery and removes its temporary editor update callback.</summary>
        private static void Cancel()
        {
            pending = false;
            EditorApplication.update -= RetryPending;
        }

        #endregion

        #region Recovery

        /// <summary>Waits for idle Edit mode. Gives up if the editor stays busy for ten seconds.</summary>
        private static void RetryPending()
        {
            if (EditorApplication.timeSinceStartup < due)
                return;
            if (!CanRetry())
            {
                if (EditorApplication.timeSinceStartup > due + 10d)
                    Cancel();
                return;
            }
            Cancel();
            Retry();
        }

        /// <summary>Resets audio with Unity's current configuration and reports the result.</summary>
        //[MenuItem("Tools/Audio Studio/Retry Editor Audio Output")]
        private static void Retry()
        {
            // Record the attempt first in case the reset logs error 60 again.
            if (!CanRetry())
                return;
            Cancel();
            SessionState.SetBool(attemptedKey, true);
            resetting = true;
            try
            {
                if (AudioSettings.Reset(AudioSettings.GetConfiguration()))
                    Debug.Log("Editor audio output reset accepted. Retry Play. If error 60 returns, check the Windows output device and restart the Editor after restoring it.");
                else
                    Debug.LogWarning("Editor audio output could not be initialized. Check the active Windows output device, then use Tools > Audio Studio > Retry Editor Audio Output or restart the Editor.");
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Editor audio recovery failed: " + exception.Message);
            }
            finally
            {
                resetting = false;
            }
        }

        /// <summary>Restricts output recovery to idle Edit mode, outside asset loading and compilation.</summary>
        /// <returns>True if the editor is idle and the reset can run.</returns>
        [MenuItem("Tools/Audio Studio/Retry Editor Audio Output", true)]
        private static bool CanRetry()
        {
            return !resetting && !EditorApplication.isPlayingOrWillChangePlaymode
                && !EditorApplication.isCompiling && !EditorApplication.isUpdating;
        }

        #endregion

        #endregion
    }
}
