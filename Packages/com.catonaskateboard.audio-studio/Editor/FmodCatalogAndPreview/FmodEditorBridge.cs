using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
#if UNITY_6000_5_OR_NEWER
using UnityEngine.Assemblies;
#endif

namespace CatOnASkateboard.AudioStudio.Editor
{
    /// <summary>Connects Audio Studio to the installed FMOD editor tools for banks and previews.</summary>
    internal static class FmodEditorBridge
    {
        #region Fields
        private static readonly Type settingsType = FindType("FMODUnity.Settings");
        private static readonly Type managerType = FindType("FMODUnity.EventManager");
        private static readonly Type utilitiesType = FindType("FMODUnity.EditorUtils");
        private static object preview;
        #endregion

        #region Properties
        internal static bool Available => settingsType != null && managerType != null && utilitiesType != null;
        #endregion

        #region Methods
        #region Connection
        /// <summary>Saves the selected source to FMOD's settings and asks it to refresh banks.</summary>
        /// <param name="connection">Source selected in the Audio Preset.</param>
        /// <returns>Status message for the Audio Studio window.</returns>
        internal static string Connect(AudioConnection connection)
        {
            // Find the installed editor integration before touching its settings.
            if (!Available)
                return "Install the official FMOD for Unity integration to connect banks and preview audio.";
            try
            {
                string projectPath = connection.UseStudioProject ? ResolvePath(connection.ProjectPath) : string.Empty;
                if (connection.UseStudioProject && (!File.Exists(projectPath)
                    || !string.Equals(Path.GetExtension(projectPath), ".fspro", StringComparison.OrdinalIgnoreCase)))
                    return "Select an existing .fspro Studio project first.";
                // Use the Studio project's export folder when the project is the source.
                string bankPath = connection.UseStudioProject
                    ? FmodBankPaths.FromProject(projectPath)
                    : ResolvePath(connection.BankPath);
                if (!Directory.Exists(bankPath))
                    return "The bank directory does not exist. Build the banks in FMOD Studio or select an existing bank directory.";

                UnityEngine.Object settings = Read(settingsType, null, "Instance") as UnityEngine.Object;
                if (settings == null)
                    return "FMOD settings could not be opened.";
                Undo.RecordObject(settings, "Connect Audio Studio to FMOD");
                Write(settings, "HasSourceProject", connection.UseStudioProject);
                Write(settings, "SourceProjectPath", PortablePath(projectPath));
                Write(settings, "SourceBankPath", PortablePath(bankPath));
                Write(settings, "HasPlatforms", connection.UseStudioProject || connection.BanksHavePlatforms);
                Write(settings, "BankLoadType", Enum.Parse(Read(settingsType, settings, "BankLoadType").GetType(),
                    connection.AutomaticBankLoading ? "All" : "None"));
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssetIfDirty(settings);
                Invoke(managerType, "RefreshBanks");
                return "FMOD connection saved; bank refresh requested.";
            }
            catch (Exception exception)
            {
                return "FMOD connection: " + exception.GetBaseException().Message;
            }
        }

        /// <summary>Resolves an FMOD source path from the Unity project folder.</summary>
        /// <param name="path">Absolute or project-relative path.</param>
        /// <returns>Absolute normalized path, or an empty string.</returns>
        internal static string ResolvePath(string path)
        {
            return string.IsNullOrWhiteSpace(path) ? string.Empty
                : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Application.dataPath), path));
        }

        /// <summary>Stores sources inside the Unity project as relative paths so they work in other checkouts.</summary>
        /// <param name="path">Resolved source path, or empty for an unused source.</param>
        /// <returns>Project-relative path when possible, otherwise the absolute path.</returns>
        private static string PortablePath(string path)
        {
            if (string.IsNullOrEmpty(path))
                return string.Empty;
            string relative = FileUtil.GetProjectRelativePath(path.Replace('\\', '/'));
            return string.IsNullOrEmpty(relative) ? path.Replace('\\', '/') : relative;
        }

        /// <summary>Asks the FMOD editor integration to refresh its bank cache.</summary>
        /// <returns>Status message or the error from FMOD.</returns>
        internal static string Refresh()
        {
            try
            {
                if (!Available)
                    return "FMOD integration is not installed; Studio metadata can still be browsed.";
                Invoke(managerType, "RefreshBanks");
                return "Bank refresh requested.";
            }
            catch (Exception exception)
            {
                return exception.GetBaseException().Message;
            }
        }
        #endregion

        #region Catalog
        /// <summary>Copies events, banks and parameters from FMOD's current cache into the picker.</summary>
        /// <param name="catalog">Destination catalog, replaced only after a successful read.</param>
        /// <returns>True if the integration supplied a bank cache.</returns>
        internal static bool ReadCatalog(List<FmodCatalogEntry> catalog)
        {
            if (!Available || !(Read(managerType, null, "Events") is IEnumerable events))
                return false;
            List<FmodCatalogEntry> result = new List<FmodCatalogEntry>();
            foreach (object item in events)
            {
                string path = Read(item.GetType(), item, "Path") as string;
                if (string.IsNullOrEmpty(path) || !path.StartsWith("event:/", StringComparison.Ordinal))
                    continue;
                FmodCatalogEntry entry = new FmodCatalogEntry
                {
                    Path = path,
                    Guid = Read(item.GetType(), item, "Guid")?.ToString(),
                    Spatial = Read(item.GetType(), item, "Is3D") is bool spatial && spatial,
                    OneShot = Read(item.GetType(), item, "IsOneShot") is bool oneShot && oneShot,
                    Source = item
                };
                if (Read(item.GetType(), item, "Banks") is IEnumerable banks)
                    foreach (object bank in banks)
                        entry.Banks.Add(Read(bank.GetType(), bank, "Name") as string ?? string.Empty);
                if (Read(item.GetType(), item, "Parameters") is IEnumerable parameters)
                    foreach (object parameter in parameters)
                        entry.Parameters.Add(new FmodCatalogParameter
                        {
                            Name = Read(parameter.GetType(), parameter, "Name") as string,
                            Minimum = Convert.ToSingle(Read(parameter.GetType(), parameter, "Min")),
                            Maximum = Convert.ToSingle(Read(parameter.GetType(), parameter, "Max")),
                            Default = Convert.ToSingle(Read(parameter.GetType(), parameter, "Default")),
                            Global = Read(parameter.GetType(), parameter, "IsGlobal") is bool global && global,
                            Labels = Read(parameter.GetType(), parameter, "Labels") as string[] ?? Array.Empty<string>()
                        });
                result.Add(entry);
            }
            catalog.Clear();
            catalog.AddRange(result);
            return true;
        }
        #endregion

        #region Preview
        /// <summary>Replaces this window's preview with the selected event from the current banks.</summary>
        /// <param name="entry">Event selected in the catalog.</param>
        /// <param name="parameters">Preview parameter overrides.</param>
        /// <param name="volume">Preview volume multiplier.</param>
        /// <returns>Status message or the error from FMOD.</returns>
        internal static string Play(FmodCatalogEntry entry, Dictionary<string, float> parameters, float volume)
        {
            Stop();
            if (!Available || entry == null)
                return "Preview needs the official FMOD integration and built banks for this event.";
            try
            {
                // Look up the current event in case its bank was rebuilt after the catalog loaded.
                object source = Invoke(managerType, "EventFromPath", entry.Path);
                if (source == null)
                    return "Build and refresh the banks containing " + entry.Path + " before previewing it.";
                Invoke(utilitiesType, "LoadPreviewBanks");
                preview = Invoke(utilitiesType, "PreviewEvent", source, parameters, volume, 0f);
                if (preview == null || !(preview.GetType().GetMethod("isValid").Invoke(preview, null) is true))
                {
                    Stop();
                    return "FMOD could not create the preview voice. Refresh its banks and check the Console.";
                }
                // Set forward and up axes so a 3D preview has a valid pose at the listener.
                MethodInfo placement = preview.GetType().GetMethod("set3DAttributes");
                object pose = Activator.CreateInstance(placement.GetParameters()[0].ParameterType);
                SetAxis(pose, "forward", "z");
                SetAxis(pose, "up", "y");
                object result = placement.Invoke(preview, new[] { pose });
                if (result.ToString() != "OK")
                {
                    Stop();
                    return "Preview placement failed: " + result;
                }
                return "Previewing " + entry.Path;
            }
            catch (Exception exception)
            {
                return "Preview: " + exception.GetBaseException().Message;
            }
        }

        /// <summary>Sets one axis in the FMOD preview pose.</summary>
        /// <param name="pose">FMOD attributes for the preview.</param>
        /// <param name="direction">Forward or up vector to edit.</param>
        /// <param name="axis">Component to set to one.</param>
        private static void SetAxis(object pose, string direction, string axis)
        {
            // Reflection returns a copy of the vector. Write it back after editing the component.
            FieldInfo field = pose.GetType().GetField(direction);
            object vector = field.GetValue(pose);
            vector.GetType().GetField(axis).SetValue(vector, 1f);
            field.SetValue(pose, vector);
        }

        /// <summary>Stops the Audio Studio preview when it is replaced or the window closes.</summary>
        internal static void Stop()
        {
            if (preview == null || utilitiesType == null)
                return;
            try
            {
                MethodInfo method = utilitiesType.GetMethod("PreviewStop", BindingFlags.Public | BindingFlags.Static);
                if (method != null)
                    method.Invoke(null, new[] { preview, Enum.ToObject(method.GetParameters()[1].ParameterType, 1) });
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Audio Studio preview cleanup: " + exception.GetBaseException().Message);
            }
            preview = null;
        }
        #endregion

        #region Editor Reflection
        /// <summary>Finds an FMOD editor type once when this bridge loads.</summary>
        /// <param name="name">Fully qualified integration type name.</param>
        /// <returns>Loaded type or null when the SDK is absent.</returns>
        private static Type FindType(string name)
        {
            // Search Unity's current assemblies so a domain reload cannot leave a stale type.
#if UNITY_6000_5_OR_NEWER
            foreach (Assembly assembly in CurrentAssemblies.GetLoadedAssemblies())
                if (assembly.GetType(name, false) is Type type)
                    return type;
#else
            // Older Unity editors use TypeCache for the loaded types.
            foreach (Type type in TypeCache.GetTypesDerivedFrom<object>())
                if (type.FullName == name)
                    return type;
#endif
            return null;
        }

        /// <summary>Reads a public integration field or property.</summary>
        /// <param name="type">Declaring integration type.</param>
        /// <param name="target">Instance, or null for static data.</param>
        /// <param name="name">Public member name.</param>
        /// <returns>Member value or null.</returns>
        private static object Read(Type type, object target, string name)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
            return type.GetProperty(name, flags)?.GetValue(target) ?? type.GetField(name, flags)?.GetValue(target);
        }

        /// <summary>Writes one supported public integration setting.</summary>
        /// <param name="target">FMOD settings asset.</param>
        /// <param name="name">Public field or property.</param>
        /// <param name="value">Requested setting.</param>
        private static void Write(object target, string name, object value)
        {
            // Let the connection panel report fields missing from the installed FMOD version.
            PropertyInfo property = target.GetType().GetProperty(name);
            if (property != null)
                property.SetValue(target, value);
            else if (target.GetType().GetField(name) is FieldInfo field)
                field.SetValue(target, value);
            else
                throw new MissingMemberException(target.GetType().FullName, name);
        }

        /// <summary>Calls a public static editor API with a matching argument count.</summary>
        /// <param name="type">Integration type providing the operation.</param>
        /// <param name="name">Public method name.</param>
        /// <param name="arguments">Operation arguments.</param>
        /// <returns>Result returned by the integration.</returns>
        private static object Invoke(Type type, string name, params object[] arguments)
        {
            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Static))
                if (method.Name == name && method.GetParameters().Length == arguments.Length)
                    return method.Invoke(null, arguments);
            throw new MissingMethodException(type.FullName, name);
        }
        #endregion
        #endregion
    }
}
