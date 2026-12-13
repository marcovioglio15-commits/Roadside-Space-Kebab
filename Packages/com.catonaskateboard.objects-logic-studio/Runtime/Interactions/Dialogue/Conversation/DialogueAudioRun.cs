using System.Collections.Generic;
using CatOnASkateboard.AudioStudio;
using UnityEngine;

namespace CatOnASkateboard.ObjectsLogicStudio
{
    /// <summary>Plays dialogue voices on a timer or as text appears and stops them when the dialogue closes.</summary>
    internal sealed class DialogueAudioRun
    {
        #region State

        private static IAudioVoice cue;
        private List<IAudioVoice> voices;
        private float nextVoice;
        private int printedCharacters;

        #endregion

        #region Properties

        /// <summary>True while this dialogue has queued, paused or active speech.</summary>
        internal bool IsPlaying => voices != null && voices.Exists(static voice => voice.IsPlaying);

        #endregion

        #region Methods
        #region Playback

        /// <summary>Starts audio after the dialogue gets the HUD.</summary>
        /// <param name="settings">Voice and result options.</param>
        /// <param name="source">Speaking object.</param>
        internal void Begin(DialogueAudioSettings settings, Transform source)
        {
            Stop();
            ResetCharacters(0);
            nextVoice = Time.time;
            Tick(settings, source, 0);
        }

        /// <summary>Resets the voice count for a new page or skips speech for text shown all at once.</summary>
        /// <param name="characters">Characters already shown without speech.</param>
        internal void ResetCharacters(int characters)
        {
            printedCharacters = characters;
        }

        /// <summary>Plays the arrival sound when a customer reaches the counter.</summary>
        /// <param name="source">Arrived object providing the cue position.</param>
        internal static void AnnounceArrival(Transform source)
        {
            PlayCue("sfx_newcustomer", source);
        }

        /// <summary>Plays a voice if the interval is due or enough characters have appeared.</summary>
        /// <param name="settings">Selected voice and timing.</param>
        /// <param name="source">Current speaker transform.</param>
        /// <param name="characters">Visible text characters revealed so far on this page.</param>
        internal void Tick(DialogueAudioSettings settings, Transform source, int characters)
        {
            // Count new letters even if this sound request will be skipped.
            int previous = printedCharacters;
            printedCharacters = characters;
            if (settings == null || settings.Voice == DialogueVoice.None || settings.PreventVoiceOverlap && IsPlaying)
                return;
            switch (settings.Mode)
            {
                case DialogueAudioMode.Interval:
                    if (Time.time < nextVoice)
                        return;
                    nextVoice = Time.time + settings.Interval;
                    break;
                case DialogueAudioMode.Characters:
                    if (characters <= previous || settings.CharactersPerVoice < 1
                        || characters / settings.CharactersPerVoice <= previous / settings.CharactersPerVoice)
                        return;
                    break;
                default:
                    return;
            }
            string key = settings.Voice switch
            {
                DialogueVoice.Hellfury => "vo_hellfury",
                DialogueVoice.Mothman => "vo_mothman",
                DialogueVoice.Fishy => "vo_fishy",
                _ => string.Empty
            };
            // Keep active handles for the Talk animation and for closing the dialogue.
            if (StudioAudio.Play(key, source) is { IsPlaying: true } voice)
            {
                voices ??= new List<IAudioVoice>();
                voices.RemoveAll(static active => !active.IsPlaying);
                voices.Add(voice);
            }
        }

        /// <summary>Stops speech and plays the selected sound after the last page.</summary>
        /// <param name="settings">Dialogue result choice.</param>
        /// <param name="source">Completing speaker.</param>
        internal void Finish(DialogueAudioSettings settings, Transform source)
        {
            Stop();
            if (settings == null || settings.Completion == DialogueResultSound.None)
                return;
            PlayCue(settings.Completion == DialogueResultSound.OrderOK ? "sfx_orderOK" : "sfx_orderNO", source);
        }

        /// <summary>Stops this dialogue's queued and playing voices.</summary>
        internal void Stop()
        {
            if (voices == null)
                return;
            foreach (IAudioVoice voice in voices)
                if (voice.IsPlaying)
                    voice.Stop();
            voices.Clear();
        }

        /// <summary>Plays an arrival or result sound in place of the previous cue.</summary>
        /// <param name="key">Arrival or result audio key.</param>
        /// <param name="source">Speaking object.</param>
        private static void PlayCue(string key, Transform source)
        {
            cue?.Stop();
            cue = StudioAudio.Play(key, source);
        }

        /// <summary>Clears the last cue handle when a new Play session starts.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            cue = null;
        }

        #endregion
        #endregion
    }
}
