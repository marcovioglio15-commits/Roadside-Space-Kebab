namespace RoadsideSpaceKebab.Audio
{
    /// <summary>Applies a voice's panning override to existing FMOD spatializers.</summary>
    internal static class GameplaySpatialization
    {
        #region Methods
        #region Panning

        /// <summary>Finds the native event groups after startup without rebuilding the DSP graph.</summary>
        /// <param name="instance">Playing event whose DSPs may still be starting.</param>
        /// <param name="blend">Panning strength from zero to one.</param>
        /// <returns>True when at least one spatial panner accepted the override.</returns>
        internal static bool TryApply(FMOD.Studio.EventInstance instance, float blend)
        {
            // Channel groups are available only after FMOD processes the event's start command.
            return instance.getChannelGroup(out FMOD.ChannelGroup group) == FMOD.RESULT.OK && Apply(group, blend);
        }

        /// <summary>Updates existing surround panners once when a voice starts or its blend changes.</summary>
        /// <param name="group">Native event group or one of its track groups.</param>
        /// <param name="blend">Requested panning strength.</param>
        /// <returns>True when a spatial panner was updated.</returns>
        private static bool Apply(FMOD.ChannelGroup group, float blend)
        {
            bool applied = false;
            group.getNumDSPs(out int count);
            // Native groups retain their DSPs; no managed collection is created during the lookup.
            for (int index = 0; index < count; index++)
                if (group.getDSP(index, out FMOD.DSP dsp) == FMOD.RESULT.OK && dsp.getType(out FMOD.DSP_TYPE type) == FMOD.RESULT.OK
                    && type == FMOD.DSP_TYPE.PAN && dsp.getParameterInt((int)FMOD.DSP_PAN.MODE, out int mode) == FMOD.RESULT.OK
                    && mode == (int)FMOD.DSP_PAN_MODE_TYPE.SURROUND
                    && dsp.setParameterFloat((int)FMOD.DSP_PAN._3D_PAN_BLEND, blend) == FMOD.RESULT.OK)
                    applied = true;
            group.getNumGroups(out int children);
            for (int index = 0; index < children; index++)
                if (group.getGroup(index, out FMOD.ChannelGroup child) == FMOD.RESULT.OK)
                    applied |= Apply(child, blend);
            return applied;
        }

        #endregion
        #endregion
    }
}
