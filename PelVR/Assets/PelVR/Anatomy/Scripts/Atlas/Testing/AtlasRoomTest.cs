#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using PelVR.Anatomy.Explorer;
using PelVR.Core;
using PelVR.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PelVR.Anatomy.Atlas
{
    /// <summary>
    /// Goes back and forth between the lobby and the shared laboratory with the rooms' own buttons, opens the atlas on every visit
    /// and checks that nothing is doubled or left over. Started by AtlasTestRunner; editor only.
    /// </summary>
    public class AtlasRoomTest : MonoBehaviour
    {
        const string LabRoom = "AnatomyLab", LobbyRoom = "Lobby";
        static readonly Vector3 Eyes = new Vector3(0f, 1.55f, 0.15f);

        readonly StringBuilder log = new StringBuilder();
        readonly List<string> errors = new List<string>();
        AtlasSelfTest.Hands hands;
        AnatomyAtlasController atlas;
        string folder;
        Action<int> finished;
        int fails;

        public void Begin(string outputFolder, Action<int> whenFinished)
        {
            folder = outputFolder;
            finished = whenFinished;
            DontDestroyOnLoad(gameObject);
            Application.logMessageReceived += OnLog;
            StartCoroutine(Guard());
        }

        void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add($"[{SceneManager.GetActiveScene().name}] {message} @ {stack.Split('\n').FirstOrDefault()}");
        }

        void LateUpdate()
        {
            var main = Camera.main;
            if (main != null && SceneManager.GetActiveScene().name == LabRoom) main.transform.SetPositionAndRotation(Eyes, Quaternion.Euler(12f, 0f, 0f));
        }

        IEnumerator Guard()
        {
            var steps = new Stack<IEnumerator>();
            steps.Push(Run());
            while (steps.Count > 0)
            {
                object current;
                try
                {
                    if (!steps.Peek().MoveNext()) { steps.Pop(); continue; }
                    current = steps.Peek().Current;
                }
                catch (Exception e) { Check(false, "exception: " + e); break; }
                if (current is IEnumerator inner) steps.Push(inner);
                else yield return current;
            }
            Check(errors.Count == 0, $"no errors in the console ({errors.Count}) {string.Join(" | ", errors.Distinct().Take(8))}");
            File.WriteAllText(Path.Combine(folder, "atlas_rooms.txt"), $"{(fails == 0 ? "ALL PASSED" : fails + " FAILED")}\n{log}");
            finished(fails);
        }

        void Check(bool ok, string what)
        {
            log.AppendLine((ok ? "OK    " : "FAIL  ") + what);
            if (!ok) fails++;
        }

        IEnumerator Until(Func<bool> done, float limit = 20f)
        {
            for (float t = 0f; t < limit && !done(); t += Time.unscaledDeltaTime) yield return null;
        }

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        IEnumerator Run()
        {
            yield return Wait(4f);
            Check(SceneManager.GetActiveScene().name == LobbyRoom, "starts in the lobby");

            yield return Go(Room.AnatomyLaboratory);
            yield return EnterLab("visit 1");
            var first = Subscriptions();
            yield return OpenBook("visit 1");
            string opened = Counts(Subscriptions());
            yield return Shot("visit1_open");
            yield return CloseBook("visit 1");
            var rested = Subscriptions(); // the explorer is set up when the book is opened for the first time and stays until the room is left
            yield return OpenBook("visit 1 again");
            Check(Counts(Subscriptions()) == opened, "visit 1: opening it again adds no listeners");
            yield return CloseBook("visit 1 again");
            Compare(rested, "visit 1, closed again");

            yield return Go(Room.Lobby);
            yield return Wait(1f);
            LeftBehind("lobby after visit 1");

            yield return Go(Room.AnatomyLaboratory);
            yield return EnterLab("visit 2");
            Compare(first, "visit 2");
            yield return Shot("visit2_closed");
            yield return OpenBook("visit 2");
            string again = Counts(Subscriptions());
            Check(again == opened, "visit 2: the open atlas listens as often as on visit 1" + (again == opened ? "" : $"\n{opened}\n{again}"));
            yield return Shot("visit2_open");
            yield return CloseBook("visit 2");
            Compare(rested, "visit 2, closed");

            ActivityMode.Enter(hideNames: false);
            atlas.Open();
            Check(atlas.State == AtlasState.Classroom, "guided learning: the book stays closed during an activity");
            ActivityMode.Exit();
            yield return null;

            // Leaving with the atlas open, which the panels don't offer but a script could do.
            yield return OpenBook("visit 2 again");
            SceneNavigator.GoTo(Room.Lobby);
            yield return Arrived(LobbyRoom);
            yield return Wait(1f);
            LeftBehind("lobby after leaving with the book open");

            yield return Go(Room.AnatomyLaboratory);
            yield return EnterLab("visit 3");
            Compare(first, "visit 3");
            yield return OpenBook("visit 3");
            yield return CloseBook("visit 3");
        }

        IEnumerator Go(Room room)
        {
            if (SceneManager.GetActiveScene().name == LobbyRoom)
            {
                SceneLoader.LoadMode(LearningMode.LearnAnatomy); // what the lobby's menu button does after the greeting
                yield return Arrived(LabRoom);
                yield break;
            }
            var button = FindObjectsByType<RoomButton>().FirstOrDefault(b => b.Room == room && b.isActiveAndEnabled);
            Check(button != null, $"{SceneManager.GetActiveScene().name}: button to {room}");
            if (button != null) button.GetComponent<Button>().onClick.Invoke();
            else SceneNavigator.GoTo(room);
            yield return Arrived(SceneNavigator.SceneFor(room));
        }

        IEnumerator Arrived(string scene)
        {
            yield return Until(() => SceneManager.GetActiveScene().name == scene && !SceneNavigator.IsLoading);
            Check(SceneManager.GetActiveScene().name == scene && SceneManager.sceneCount == 1, "arrived in " + scene);
        }

        IEnumerator EnterLab(string visit)
        {
            yield return Wait(2f);
            Check(SceneManager.GetActiveScene().path == "Assets/PelVR/Scenes/AnatomyLab.unity", visit + ": the shared laboratory is loaded");
            Single<AnatomyAtlasController>(visit);
            Single<AtlasBook>(visit);
            Single<AtlasBookPrompt>(visit);
            Single<AtlasUI>(visit);
            Single<AtlasPanelSwitch>(visit);
            Single<SharedAnatomyModel>(visit);
            Single<AnatomySelectionService>(visit);
            Single<VirtualKeyboard>(visit);
            Check(FindObjectsByType<EventSystem>().Length == 1, visit + ": one active EventSystem");
            atlas = FindAnyObjectByType<AnatomyAtlasController>();
            hands = new AtlasSelfTest.Hands();
            atlas.Source = hands;
            FindAnyObjectByType<AtlasBookPrompt>().Source = hands;
            Check(atlas.State == AtlasState.Classroom && atlas.Model.Owner == AnatomyModelOwner.Classroom, visit + ": the classroom has the model");
            Check(!AnatomyInfoPanel.Suppressed && !StructureNameTag.Suppressed, visit + ": info cards and name tags are on");
            Check(FindObjectsByType<UIPanel>().Any(p => p.name == "Lab_Controls" && p.IsOpen), visit + ": the classroom's panel is open");
        }

        void Single<T>(string visit) where T : Component
        {
            int n = FindObjectsByType<T>(FindObjectsInactive.Include).Length;
            Check(n == 1, $"{visit}: one {typeof(T).Name} ({n})");
        }

        IEnumerator OpenBook(string visit)
        {
            hands.Right.Position = new Vector3(0.25f, 1.15f, 0.3f);
            hands.Right.PointAt(atlas.Book.PointTarget.bounds.center);
            yield return Wait(0.6f);
            Check(atlas.Book.Highlighted, visit + ": the ray lights the book up");
            hands.Right.Trigger = true;
            yield return null;
            hands.Right.Trigger = false;
            yield return Until(() => atlas.State == AtlasState.Atlas);
            hands.Right.Rotation = Quaternion.Euler(80f, 0f, 0f);
            yield return Wait(1f);
            Check(atlas.State == AtlasState.Atlas && atlas.Model.Owner == AnatomyModelOwner.Atlas, visit + ": the book opens the atlas");
            Check(FindObjectsByType<AnatomySelectionService>().Length == 1, visit + ": still one model");
            Check(Switches() == 1, $"{visit}: the panel button is listened to once ({Switches()})");
            var explorer = atlas.Session.Controller;
            int heard = 0;
            Action count = () => heard++;
            explorer.SelectionChanged += count;
            explorer.SelectEntry(explorer.Selection.Catalog.GetWhole("Sacrum_Coccyx"));
            explorer.SelectionChanged -= count;
            Check(explorer.Multi.Items.Count == 1 && heard == 1, $"{visit}: one selection, reported once ({heard})");
            yield return Wait(0.5f); // the tool bar's buttons settle
        }

        IEnumerator CloseBook(string visit)
        {
            atlas.Close();
            yield return Until(() => atlas.State == AtlasState.Classroom);
            yield return Wait(0.5f);
            Check(atlas.State == AtlasState.Classroom && atlas.Model.Owner == AnatomyModelOwner.Classroom && atlas.Book.Openness <= 0f, visit + ": closed, the classroom has the model again");
            Check(Switches() == 0, visit + ": the panel button is off");
            Check(!AnatomyInfoPanel.Suppressed && !StructureNameTag.Suppressed, visit + ": info cards and name tags are on again");
        }

        void LeftBehind(string where)
        {
            Check(FindObjectsByType<AnatomyAtlasController>(FindObjectsInactive.Include).Length == 0 && FindObjectsByType<AtlasUI>(FindObjectsInactive.Include).Length == 0
                && FindObjectsByType<AnatomySelectionService>(FindObjectsInactive.Include).Length == 0, where + ": nothing of the atlas or the model is left");
            Check(Switches() == 0, where + ": the panel button is off");
            Check(!AnatomyInfoPanel.Suppressed && !StructureNameTag.Suppressed, where + ": info cards and name tags are on");
            var dead = Subscriptions().Where(s => s.dead > 0).Select(s => $"{s.name} {s.dead}").ToArray();
            Check(dead.Length == 0, $"{where}: no event still calls an object of the old room {string.Join(", ", dead)}");
        }

        static int Switches() => InputSystem.ListEnabledActions().Count(a => a.name == "Toggle atlas panels");

        /// <summary>Who listens to the app's static events, and how many of them no longer exist.</summary>
        static List<(string name, int all, int dead)> Subscriptions()
        {
            var found = new List<(string, int, int)>();
            foreach (var type in AppDomain.CurrentDomain.GetAssemblies().SelectMany(Types).Where(t => t.Namespace != null && t.Namespace.StartsWith("PelVR") && !t.ContainsGenericParameters))
                foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                    if (typeof(Delegate).IsAssignableFrom(field.FieldType) && type.GetEvent(field.Name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) != null)
                    {
                        var list = ((Delegate)field.GetValue(null))?.GetInvocationList() ?? Array.Empty<Delegate>();
                        found.Add(($"{type.Name}.{field.Name}", list.Length, list.Count(d => d.Target is UnityEngine.Object o && o == null)));
                    }
            return found;
        }

        static Type[] Types(Assembly assembly)
        {
            try { return assembly.GetTypes(); }
            catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null).ToArray(); }
        }

        static string Counts(List<(string name, int all, int dead)> list) => string.Join(", ", list.Select(s => $"{s.name}={s.all}"));

        void Compare(List<(string name, int all, int dead)> before, string when)
        {
            var now = Subscriptions();
            bool same = Counts(now) == Counts(before);
            Check(same && now.All(s => s.dead == 0), $"{when}: as many listeners as the first time" + (same ? $" ({Counts(now)})" : $"\n{Counts(before)}\n{Counts(now)}"));
        }

        IEnumerator Shot(string name)
        {
            var view = new GameObject("TestCamera").AddComponent<Camera>();
            view.enabled = false;
            view.fieldOfView = 80f;
            view.nearClipPlane = 0.05f;
            view.transform.SetPositionAndRotation(Eyes, Quaternion.LookRotation(new Vector3(0.05f, -0.3f, 1f)));
            var texture = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(view, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
            var before = RenderTexture.active;
            RenderTexture.active = texture;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            image.Apply();
            RenderTexture.active = before;
            File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), image.EncodeToJPG(85));
            Destroy(image);
            texture.Release();
            Destroy(texture);
            Destroy(view.gameObject);
            yield return null;
        }
    }
}
#endif
