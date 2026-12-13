using System;
using System.Collections.Generic;

namespace CatOnASkateboard.AudioStudio
{
    /// <summary>Reports invalid event keys and playback settings while keeping the entered values.</summary>
    public static class AudioValidation
    {
        #region Methods
        #region Validation
        /// <summary>Checks bus paths, catalog entries, menu keys and music settings for the preset window.</summary>
        /// <param name="preset">Audio configuration to inspect.</param>
        /// <param name="messages">Destination warning list.</param>
        public static void Collect(AudioPreset preset, List<string> messages)
        {
            if (preset == null)
            {
                messages.Add("Select an audio preset.");
                return;
            }
            if (preset.Playback.Enabled)
            {
                Nonnegative(preset.Playback.MasterVolume, "Master volume", messages);
                Distances(preset.Playback.MinimumDistance, preset.Playback.MaximumDistance, "Default", messages);
            }
            Nonnegative(preset.Routing.SfxVolume, "SFX volume", messages);
            Nonnegative(preset.Routing.MusicVolume, "Music volume", messages);
            foreach (string bus in new[] { preset.Routing.MasterBus, preset.Routing.SfxBus, preset.Routing.MusicBus })
                if (!string.IsNullOrEmpty(bus) && !bus.StartsWith("bus:/", StringComparison.Ordinal))
                    messages.Add("Bus paths must start with bus:/.");
            if (!float.IsFinite(preset.MusicCrossfadeSeconds) || preset.MusicCrossfadeSeconds <= 0f)
                messages.Add("Music crossfade must be finite and greater than zero.");

            // Keep the event keys for the menu checks after the catalog pass.
            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (AudioBinding binding in preset.Events)
            {
                if (binding == null)
                {
                    messages.Add("Remove null event entries.");
                    continue;
                }
                Identity(binding.Key, keys, "Event", messages);
                EventPath(binding.EventPath, binding.Key, messages);
                Nonnegative(binding.Volume, binding.Key + " volume", messages);
                if (!float.IsFinite(binding.Pitch) || binding.Pitch <= 0f)
                    messages.Add(binding.Key + ": pitch must be positive and finite.");
                if (binding.Spatialize && binding.OverrideDistances)
                    Distances(binding.MinimumDistance, binding.MaximumDistance, binding.Key, messages);
                if (binding.LimitRate && (binding.MaxPlays < 1 || !float.IsFinite(binding.WindowSeconds) || binding.WindowSeconds <= 0f))
                    messages.Add(binding.Key + ": rate limits need positive plays and a positive finite window.");
                HashSet<string> parameters = new HashSet<string>(StringComparer.Ordinal);
                foreach (AudioParameter parameter in binding.Parameters)
                {
                    Identity(parameter.Name, parameters, binding.Key + " parameter", messages);
                    if (!float.IsFinite(parameter.Value))
                        messages.Add(binding.Key + ": parameter values must be finite.");
                }
            }
            if (preset.Menu != null)
            {
                MenuEvent(preset.Menu.Music, preset.Menu.MusicEvent, "Menu music", keys, messages);
                MenuEvent(preset.Menu.Hover, preset.Menu.HoverEvent, "UI hover", keys, messages);
                MenuEvent(preset.Menu.Confirm, preset.Menu.ConfirmEvent, "UI confirmation", keys, messages);
            }
            // Music contexts have their own names, separate from event keys.
            keys.Clear();
            foreach (AudioMusic music in preset.Music)
            {
                Identity(music.Context, keys, "Music context", messages);
                if (!music.Enabled)
                    continue;
                EventPath(music.EventPath, music.Context, messages);
                Nonnegative(music.Volume, music.Context + " volume", messages);
            }
        }

        /// <summary>Warns if a level is negative, infinite or NaN.</summary>
        /// <param name="value">Configured level.</param>
        /// <param name="label">Field name to show in the warning.</param>
        /// <param name="messages">Destination warnings.</param>
        private static void Nonnegative(float value, string label, List<string> messages)
        {
            if (!float.IsFinite(value) || value < 0f)
                messages.Add(label + " must be finite and nonnegative.");
        }

        /// <summary>Checks that an enabled menu sound has a key in the event list.</summary>
        /// <param name="enabled">Whether the menu uses this sound.</param>
        /// <param name="key">Requested event key.</param>
        /// <param name="label">Trigger label for the warning.</param>
        /// <param name="keys">Known event keys.</param>
        /// <param name="messages">Destination warnings.</param>
        private static void MenuEvent(bool enabled, string key, string label, HashSet<string> keys, List<string> messages)
        {
            if (enabled && (string.IsNullOrWhiteSpace(key) || !keys.Contains(key)))
                messages.Add(label + ": choose an existing event key.");
        }

        /// <summary>Checks that both 3D distances are finite and the far distance exceeds the near distance.</summary>
        /// <param name="minimum">Distance where the sound starts to get quieter.</param>
        /// <param name="maximum">Distance where it reaches the far-volume limit.</param>
        /// <param name="label">Event or preset named in the warning.</param>
        /// <param name="messages">Destination warnings.</param>
        private static void Distances(float minimum, float maximum, string label, List<string> messages)
        {
            if (!float.IsFinite(minimum) || !float.IsFinite(maximum) || minimum < 0f || maximum <= minimum)
                messages.Add(label + ": maximum distance must exceed a nonnegative minimum.");
        }

        /// <summary>Warns when an event, parameter or context name is empty or repeated.</summary>
        /// <param name="key">Configured identifier.</param>
        /// <param name="keys">Identifiers already encountered.</param>
        /// <param name="label">Collection label.</param>
        /// <param name="messages">Destination warnings.</param>
        private static void Identity(string key, HashSet<string> keys, string label, List<string> messages)
        {
            if (string.IsNullOrWhiteSpace(key) || !keys.Add(key))
                messages.Add(label + ": keys must be nonempty and unique.");
        }

        /// <summary>Accepts an empty path during setup and checks the format of assigned paths.</summary>
        /// <param name="path">Event path saved in the preset.</param>
        /// <param name="label">Event or context named in the warning.</param>
        /// <param name="messages">Destination warnings.</param>
        private static void EventPath(string path, string label, List<string> messages)
        {
            if (!string.IsNullOrEmpty(path) && (!path.StartsWith("event:/", StringComparison.Ordinal) || path.Length <= 7))
                messages.Add(label + ": choose a complete event:/ path.");
        }
        #endregion
        #endregion
    }
}
