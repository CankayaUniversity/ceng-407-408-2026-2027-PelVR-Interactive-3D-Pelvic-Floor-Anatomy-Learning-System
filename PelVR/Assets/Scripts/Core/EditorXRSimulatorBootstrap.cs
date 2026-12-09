#if UNITY_EDITOR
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize()
        {
            var watcher = new GameObject("PelVR_EditorMouseUI") { hideFlags = HideFlags.HideAndDontSave };
            Object.DontDestroyOnLoad(watcher);
            watcher.AddComponent<MouseRaycasterInstaller>();
            SpawnIfNoHeadset();
        }

        static void SpawnIfNoHeadset()
        {
            // A scene may already contain one (e.g. the UI sandbox); keep it alive across room changes.
            if (XRInteractionSimulator.instance != null)
            {
                Object.DontDestroyOnLoad(XRInteractionSimulator.instance.gameObject);
                return;
            }

            var manager = XRGeneralSettings.Instance != null ? XRGeneralSettings.Instance.Manager : null;
            bool headsetRunning = manager != null && manager.activeLoader != null && XRSettings.isDeviceActive;
            if (headsetRunning) return;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning($"No XR headset detected and the XR Interaction Simulator prefab is missing at {SimulatorPrefabPath}. " +
                                 "Import it from Package Manager > XR Interaction Toolkit > Samples.");
                return;
            }

            var simulator = Object.Instantiate(prefab);
            simulator.name = prefab.name;
            Object.DontDestroyOnLoad(simulator);
            Debug.Log("PelVR: no XR headset detected, using the XR Interaction Simulator (editor only).");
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
