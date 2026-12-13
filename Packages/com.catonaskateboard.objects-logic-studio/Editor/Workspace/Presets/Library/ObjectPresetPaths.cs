using System;
using System.Collections.Generic;

namespace CatOnASkateboard.ObjectsLogicStudio.Editor
{
    /// <summary>Maps settings groups to the saved component fields they can replace.</summary>
    internal static class ObjectPresetPaths
    {
        #region Methods

        #region Mapping

        /// <summary>Lists the fields that group presets will fill during a full card import.</summary>
        /// <param name="preset">Main interaction preset containing the overrides.</param>
        /// <param name="feature">Matching destination interaction.</param>
        /// <returns>Component paths to skip when importing the card's base settings.</returns>
        internal static HashSet<string> Overrides(ObjectInteractionPreset preset, ObjectInteraction feature)
        {
            HashSet<string> paths = new HashSet<string>(StringComparer.Ordinal);
            if (preset == null || preset.Groups == null || InteractionRuntimeCatalog.KindOf(feature) is not InteractionRuntimeKind kind)
                return paths;
            foreach (ObjectGroupPreset group in preset.Groups)
                if (group != null && group.Group?.Paths != null)
                    foreach (string path in group.Group.Paths)
                    {
                        string runtime = Component(path, kind);
                        if (!string.IsNullOrEmpty(runtime))
                            paths.Add(runtime);
                    }
            return paths;
        }

        /// <summary>Finds the component field for a saved workspace path.</summary>
        /// <param name="path">Field path stored in the group preset.</param>
        /// <param name="kind">Destination interaction family.</param>
        /// <returns>Path on the component, or an empty string for a workspace-only field.</returns>
        internal static string Component(string path, InteractionRuntimeKind kind)
        {
            if (path.StartsWith("Draft.", StringComparison.Ordinal))
                return "configuration." + path.Substring(6);
            // Each card family uses its own draft root.
            string prefix = kind == InteractionRuntimeKind.Hover ? "Binding." : kind is InteractionRuntimeKind.Grab or InteractionRuntimeKind.Drop
                or InteractionRuntimeKind.Throw or InteractionRuntimeKind.Dispenser or InteractionRuntimeKind.Container
                or InteractionRuntimeKind.TriggerAnimation or InteractionRuntimeKind.Eject ? "Single.Draft." : "Extended.Draft.";
            if (!path.StartsWith(prefix, StringComparison.Ordinal))
                return string.Empty;
            string field = path.Substring(prefix.Length);
            int separator = field.IndexOf('.');
            string name = separator < 0 ? field : field.Substring(0, separator);
            string suffix = separator < 0 ? string.Empty : field.Substring(separator);
            string root = name switch
            {
                "Name" => "interactionName",
                "Enabled" => "m_Enabled",
                "DrawGizmos" => "drawGizmos",
                "Action" => "action",
                "StartAction" => kind == InteractionRuntimeKind.Dialogue ? "startAction" : "action",
                "AdvanceAction" => "advanceAction",
                "ToolRequirement" => "toolRequirement",
                "FlagChange" => "flagChange",
                "VisualEffect" => "visualEffect",
                "AnchorPath" => "anchor",
                "OrdersCompletionId" => "settings.CompletionSource",
                "Release" => "physics",
                "Throw" => "trajectory",
                "Unlock" or "AssemblyProduct" => string.Empty,
                _ => "settings"
            };
            // These drafts keep local IDs next to the saved settings.
            if (name is "Unlock" or "AssemblyProduct")
            {
                if (suffix.StartsWith(".Settings", StringComparison.Ordinal))
                    return "settings" + suffix.Substring(9);
                return suffix switch { ".TargetId" => "settings.Target", ".ReplacementId" => "settings.Replacement", _ => string.Empty };
            }
            return root + suffix;
        }

        #endregion

        #endregion
    }
}
