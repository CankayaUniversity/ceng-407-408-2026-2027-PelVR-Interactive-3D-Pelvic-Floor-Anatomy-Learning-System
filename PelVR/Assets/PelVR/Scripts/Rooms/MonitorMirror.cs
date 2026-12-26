using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PelVR.Rooms
{
    public class MonitorMirror : MonoBehaviour
    {
        [SerializeField] RawImage sourceGraph;
        [SerializeField] TMP_Text sourceStats;
        [SerializeField] TMP_Text sourceVitals;
        [SerializeField] RawImage graph;
        [SerializeField] TMP_Text stats;
        [SerializeField] TMP_Text vitals;

        void LateUpdate()
        {
            if (graph.texture != sourceGraph.texture)
                graph.texture = sourceGraph.texture;
            if (stats.text != sourceStats.text)
                stats.text = sourceStats.text;
            if (vitals.text != sourceVitals.text)
                vitals.text = sourceVitals.text;
        }
    }
}
