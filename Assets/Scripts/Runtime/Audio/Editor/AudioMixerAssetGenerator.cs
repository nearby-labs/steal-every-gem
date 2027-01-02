#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace StealEveryGem.Audio.Editor
{
    /// <summary>
    /// Creates the mixer asset through Unity's internal editor mixer controller by reflection. The public runtime
    /// AudioMixer API cannot author group hierarchies, and direct references to controller types do not compile because
    /// those editor types are internal. Reflection keeps this generator compatible with Unity beta API surface changes;
    /// failure is explicit and non-fatal because the runtime also has a deterministic bus-matrix fallback.
    /// </summary>
    [InitializeOnLoad]
    public static class AudioMixerAssetGenerator
    {
        private const string MenuPath = "Steal Every Gem/Audio/Generate Mixer Asset";

        static AudioMixerAssetGenerator()
        {
            EditorApplication.delayCall += EnsureMixerExists;
        }

        [MenuItem(MenuPath)]
        public static void GenerateMenu()
        {
            Generate(force: true);
        }

        public static void EnsureMixerExists()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            Generate(force: false);
        }

        public static bool Generate(bool force)
        {
            string path = AudioResourcePaths.MixerAssetPath;
            if (!force && AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>(path) != null)
            {
                return true;
            }

            try
            {
                string? directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                if (force && AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>(path) != null)
                {
                    AssetDatabase.DeleteAsset(path);
                }

                Assembly editorAssembly = typeof(UnityEditor.Editor).Assembly;
                Type? controllerType = editorAssembly.GetType("UnityEditor.Audio.AudioMixerController");
                Type? exposedParameterType = editorAssembly.GetType("UnityEditor.Audio.ExposedAudioParameter");
                if (controllerType == null || exposedParameterType == null)
                {
                    Debug.LogWarning("Audio mixer generation skipped: Unity editor mixer controller types were not found.");
                    return false;
                }

                object? controller = controllerType.GetMethod("CreateMixerControllerAtPath", BindingFlags.Public | BindingFlags.Static)?.Invoke(null, new object[] { path });
                if (controller == null)
                {
                    Debug.LogWarning("Audio mixer generation failed: CreateMixerControllerAtPath returned null.");
                    return false;
                }

                object? master = controllerType.GetProperty("masterGroup")?.GetValue(controller);
                if (master == null)
                {
                    Debug.LogWarning("Audio mixer generation failed: master group was unavailable.");
                    return false;
                }

                var groups = new Dictionary<AudioBusId, object>
                {
                    { AudioBusId.Master, master }
                };

                MethodInfo? createGroup = controllerType.GetMethod("CreateNewGroup");
                MethodInfo? addChild = controllerType.GetMethod("AddChildToParent");
                if (createGroup == null || addChild == null)
                {
                    Debug.LogWarning("Audio mixer generation failed: group authoring methods were unavailable.");
                    return false;
                }

                for (int busValue = (int)AudioBusId.Music; busValue < AudioBusHierarchy.BusCount; busValue++)
                {
                    var bus = (AudioBusId)busValue;
                    string groupName = AudioBusHierarchy.GetMixerGroupName(bus);
                    object? group = createGroup.Invoke(controller, new object[] { groupName, false });
                    if (group == null)
                    {
                        throw new InvalidOperationException("CreateNewGroup returned null for " + groupName);
                    }

                    object parent = groups[AudioBusHierarchy.GetParent(bus)];
                    addChild.Invoke(controller, new[] { group, parent });
                    groups.Add(bus, group);
                }

                // Group faders stay at unity here. Creative trims live in AudioBusMatrix so they remain independent
                // from user-facing exposed volume parameters; the fallback path then matches mixer playback exactly.
                ExposeVolumeParameters(controllerType, exposedParameterType, controller, groups);
                EditorUtility.SetDirty((UnityEngine.Object)controller);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("Generated original adaptive audio mixer at " + path);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogException(new InvalidOperationException("Audio mixer generation failed. Runtime fallback mixing remains available.", ex));
                return false;
            }
        }

        private static void ExposeVolumeParameters(Type controllerType, Type exposedParameterType, object controller, Dictionary<AudioBusId, object> groups)
        {
            var exposures = new List<KeyValuePair<AudioBusId, string>>
            {
                new KeyValuePair<AudioBusId, string>(AudioBusId.Master, AudioMixerParameterNames.MasterVolume),
                new KeyValuePair<AudioBusId, string>(AudioBusId.Music, AudioMixerParameterNames.MusicVolume),
                new KeyValuePair<AudioBusId, string>(AudioBusId.Ambience, AudioMixerParameterNames.AmbienceVolume),
                new KeyValuePair<AudioBusId, string>(AudioBusId.Gameplay, AudioMixerParameterNames.GameplayVolume),
                new KeyValuePair<AudioBusId, string>(AudioBusId.Gems, AudioMixerParameterNames.GemsVolume),
                new KeyValuePair<AudioBusId, string>(AudioBusId.ToolsPlayer, AudioMixerParameterNames.PlayerToolsVolume),
                new KeyValuePair<AudioBusId, string>(AudioBusId.Machines, AudioMixerParameterNames.MachinesVolume),
                new KeyValuePair<AudioBusId, string>(AudioBusId.Drones, AudioMixerParameterNames.DronesVolume),
                new KeyValuePair<AudioBusId, string>(AudioBusId.Ui, AudioMixerParameterNames.UiVolume),
                new KeyValuePair<AudioBusId, string>(AudioBusId.Stingers, AudioMixerParameterNames.StingersVolume),
                new KeyValuePair<AudioBusId, string>(AudioBusId.AccessibilityCues, AudioMixerParameterNames.AccessibilityVolume)
            };

            Array parameters = Array.CreateInstance(exposedParameterType, exposures.Count);
            FieldInfo? guidField = exposedParameterType.GetField("guid");
            FieldInfo? nameField = exposedParameterType.GetField("name");
            PropertyInfo? exposedProperty = controllerType.GetProperty("exposedParameters");
            if (guidField == null || nameField == null || exposedProperty == null)
            {
                Debug.LogWarning("Audio mixer exposed parameters could not be authored; mixer groups still exist.");
                return;
            }

            for (int i = 0; i < exposures.Count; i++)
            {
                object group = groups[exposures[i].Key];
                object? guid = group.GetType().GetMethod("GetGUIDForVolume")?.Invoke(group, Array.Empty<object>());
                object boxed = Activator.CreateInstance(exposedParameterType);
                guidField.SetValue(boxed, guid);
                nameField.SetValue(boxed, exposures[i].Value);
                parameters.SetValue(boxed, i);
            }

            exposedProperty.SetValue(controller, parameters);
        }
    }
}
