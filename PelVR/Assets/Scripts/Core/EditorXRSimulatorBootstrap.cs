#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.UI;
using PelVR.UI;
using UnityEngine.XR.Management;

namespace PelVR
{
    /// <summary>
    /// Editor only: when Play mode starts without a headset (no active OpenXR runtime), spawns the
    /// XR Interaction Simulator so every scene can be tested with mouse and keyboard.
    /// With a headset connected (e.g. Quest Link) nothing is spawned. Never included in builds.
    /// Unlike XRI's own auto-instantiate setting, this checks for a headset and changes no project settings.
    /// It also gives every XR panel an EditorMouseUIRaycaster so the desktop mouse can click panels, both
    /// directly and through the simulator's point-and-click mode (which needs a mouse UI raycast to find them).
    /// </summary>
    static class EditorXRSimulatorBootstrap
    {
        const string SimulatorPrefabPath =
            "Assets/Samples/XR Interaction Toolkit/3.6.1/XR Interaction Simulator/XR Interaction Simulator.prefab";

        // With Quest Link the OpenXR session starts a few frames after the first scene loads, so the headset is not
        // visible yet when Play mode begins. Wait this long for it before falling back to the simulator.
        const float HeadsetWaitSeconds = 3f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize()
        {
            var watcher = new GameObject("PelVR_EditorMouseUI") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(watcher);
            watcher.AddComponent<MouseRaycasterInstaller>();

            // A scene may already contain one (e.g. the UI sandbox); keep it alive across room changes.
            var existing = Object.FindAnyObjectByType<XRInteractionSimulator>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Object.DontDestroyOnLoad(existing.gameObject);
                return;
            }
            watcher.AddComponent<SimulatorSpawner>();
        }

        /// <summary>A real headset: an XR loader is running and a head-mounted device is tracked (simulated ones are not listed here).</summary>
        static bool HeadsetPresent()
        {
            var manager = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
            if (manager == null || manager.activeLoader == null) return false;
            if (XRSettings.isDeviceActive) return true;
            var heads = new List<InputDevice>();
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.HeadMounted, heads);
            return heads.Count > 0;
        }

        /// <summary>
        /// Spawns the simulator only once no headset turned up, and removes it again if one connects later, so the
        /// simulated head never overrides a real one.
        /// </summary>
        sealed class SimulatorSpawner : MonoBehaviour
        {
            GameObject spawned;

            IEnumerator Start()
            {
                var manager = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
                // No XR runtime at all: nothing to wait for.
                if (manager != null && manager.activeLoader != null)
                {
                    float until = Time.realtimeSinceStartup + HeadsetWaitSeconds;
                    while (Time.realtimeSinceStartup < until)
                    {
                        if (HeadsetPresent()) yield break;
                        yield return null;
                    }
                }
                if (HeadsetPresent() || FindAnyObjectByType<XRInteractionSimulator>(FindObjectsInactive.Include) != null) yield break;

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefabPath);
                if (prefab == null)
                {
                    Debug.LogWarning($"No XR headset detected and the XR Interaction Simulator prefab is missing at {SimulatorPrefabPath}. " +
                                     "Import it from Package Manager > XR Interaction Toolkit > Samples.");
                    yield break;
                }
                spawned = Instantiate(prefab);
                spawned.name = prefab.name;
                DontDestroyOnLoad(spawned);
                Debug.Log("PelVR: no XR headset detected, using the XR Interaction Simulator (editor only).");
            }

            void Update()
            {
                if (spawned == null || !HeadsetPresent()) return;
                Destroy(spawned);
                spawned = null;
                Debug.Log("PelVR: XR headset connected, removed the XR Interaction Simulator.");
            }
        }

        /// <summary>Adds mouse raycasters to XR canvases and the camera, including ones created later (dropdown lists, new rooms).</summary>
        sealed class MouseRaycasterInstaller : MonoBehaviour
        {
            float nextScan;

            void Update()
            {
                if (Time.unscaledTime < nextScan) return;
                nextScan = Time.unscaledTime + 0.25f;
                foreach (var xrRaycaster in Object.FindObjectsByType<TrackedDeviceGraphicRaycaster>(FindObjectsInactive.Include))
                {
                    if (!xrRaycaster.TryGetComponent<EditorMouseUIRaycaster>(out _))
                        xrRaycaster.gameObject.AddComponent<EditorMouseUIRaycaster>();
                }

                // 3D objects with pointer handlers (anatomy structures) need a physics raycaster for the mouse.
                var cam = Camera.main;
                if (cam != null && !cam.TryGetComponent<EditorMousePhysicsRaycaster>(out _))
                    cam.gameObject.AddComponent<EditorMousePhysicsRaycaster>();
            }
        }
    }
}
#endif
