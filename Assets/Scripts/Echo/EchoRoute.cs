using UnityEngine;

namespace EchoRun
{
    /// <summary>
    /// Draws the part of the player's recorded path that the echo has not replayed yet: a glowing line from the
    /// echo (violet) to where the player was most recently (cyan). The echo "eats" it as it replays.
    /// Difficulty limits how far ahead of the echo the line is drawn; the far end fades out smoothly.
    /// Built as a mesh strip into preallocated buffers, so it does not allocate per frame.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class EchoRoute : MonoBehaviour
    {
        [Tooltip("Points closer together than this are merged (e.g. while the player stands still).")]
        [SerializeField] private float minPointSpacing = 0.03f;

        private GameConfig config;
        private EchoRecorder history;
        private Mesh mesh;
        private Vector2[] points;
        private float[] pointTimes;
        private Vector3[] vertices;
        private Color32[] colors;
        private Vector2[] uvs;
        private int[] triangles;
        private float visibleSeconds;

        public int PointCount { get; private set; }
        public float VisibleStart { get; private set; }
        public float VisibleEnd { get; private set; }

        public Vector2 GetPoint(int index)
        {
            return points[index];
        }

        public void Initialize(GameConfig gameConfig, EchoRecorder echoHistory)
        {
            config = gameConfig;
            history = echoHistory;
            int maxPoints = history.Capacity + 2;
            points = new Vector2[maxPoints];
            pointTimes = new float[maxPoints];
            vertices = new Vector3[maxPoints * 2];
            colors = new Color32[maxPoints * 2];
            uvs = new Vector2[maxPoints * 2];
            triangles = new int[(maxPoints - 1) * 6];
            for (int i = 0; i < maxPoints; i++)
            {
                uvs[2 * i] = new Vector2(0.5f, 0f);
                uvs[2 * i + 1] = new Vector2(0.5f, 1f);
            }

            for (int i = 0; i < maxPoints - 1; i++)
            {
                int v = 2 * i;
                int t = 6 * i;
                triangles[t] = v;
                triangles[t + 1] = v + 2;
                triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }

            mesh = new Mesh { name = "EchoRoute" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            visibleSeconds = float.PositiveInfinity;
            Clear();
        }

        /// <summary>Seconds of route drawn ahead of the echo. At or above the echo delay means the whole route.</summary>
        public void SetVisibleSeconds(float seconds)
        {
            visibleSeconds = seconds >= config.echoDelay ? float.PositiveInfinity : Mathf.Max(0f, seconds);
        }

        public void Clear()
        {
            PointCount = 0;
            VisibleStart = 0f;
            VisibleEnd = 0f;
            mesh.Clear();
        }

        /// <summary>
        /// Path-time window to draw: from where the echo is (its playback time, or the run start) up to
        /// <paramref name="visibleSeconds"/> past that, never beyond now. False when the window is empty.
        /// </summary>
        public static bool VisibleWindow(float runTime, float echoPlaybackTime, float visibleSeconds, float oldestTime,
            out float start, out float end)
        {
            start = Mathf.Max(oldestTime, echoPlaybackTime);
            end = Mathf.Min(runTime, echoPlaybackTime + visibleSeconds);
            return end > start;
        }

        /// <param name="echoPlaybackTime">Path time the echo is at (see EchoPlayback.PlaybackTime).</param>
        public void Tick(float runTime, float echoPlaybackTime)
        {
            PointCount = 0;
            if (history.Count == 0
                || !VisibleWindow(runTime, echoPlaybackTime, visibleSeconds, history.OldestTime, out float start, out float end))
            {
                VisibleStart = VisibleEnd = 0f;
                mesh.Clear();
                return;
            }

            VisibleStart = start;
            VisibleEnd = end;
            history.TrySample(start, out Vector2 first);
            AddPoint(start, first, true);
            for (int i = history.FirstIndexAfter(start); i < history.Count && history.TimeAt(i) < end; i++)
            {
                AddPoint(history.TimeAt(i), history.PositionAt(i), false);
            }

            history.TrySample(end, out Vector2 last);
            AddPoint(end, last, true);
            BuildMesh(runTime, echoPlaybackTime, end);
        }

        private void AddPoint(float time, Vector2 position, bool isEnd)
        {
            bool close = PointCount > 0
                && (position - points[PointCount - 1]).sqrMagnitude < minPointSpacing * minPointSpacing;
            if (close && !isEnd)
            {
                return;
            }

            // A closing end point that lands on the previous point replaces it, keeping the strip non-degenerate.
            int index = close && PointCount > 1 ? PointCount - 1 : PointCount;
            points[index] = position;
            pointTimes[index] = time;
            PointCount = index + 1;
        }

        private void BuildMesh(float runTime, float echoPlaybackTime, float end)
        {
            mesh.Clear();
            int n = PointCount;
            if (n < 2)
            {
                return;
            }

            float halfWidth = config.routeWidth * 0.5f;
            float lag = Mathf.Max(0.01f, runTime - echoPlaybackTime);
            bool fadesOut = end < runTime - 1e-4f;
            Color echoEnd = config.echoColor;
            Color playerEnd = config.playerColor;
            Vector2 normal = Vector2.up;

            for (int i = 0; i < n; i++)
            {
                Vector2 dir = points[Mathf.Min(i + 1, n - 1)] - points[Mathf.Max(i - 1, 0)];
                if (dir.sqrMagnitude > 1e-10f)
                {
                    normal = new Vector2(-dir.y, dir.x).normalized;
                }

                Vector2 p = points[i];
                vertices[2 * i] = p + normal * halfWidth;
                vertices[2 * i + 1] = p - normal * halfWidth;

                // Colour by age: violet where the echo is about to be, cyan where the player just was.
                float freshness = Mathf.Clamp01((pointTimes[i] - echoPlaybackTime) / lag);
                Color c = Color.Lerp(echoEnd, playerEnd, freshness);
                float alpha = config.routeAlpha;
                if (fadesOut)
                {
                    alpha *= Mathf.SmoothStep(0f, 1f, (end - pointTimes[i]) / config.routeFadeSeconds);
                }

                c.a = alpha;
                Color32 c32 = c;
                colors[2 * i] = c32;
                colors[2 * i + 1] = c32;
            }

            mesh.SetVertices(vertices, 0, 2 * n);
            mesh.SetColors(colors, 0, 2 * n);
            mesh.SetUVs(0, uvs, 0, 2 * n);
            mesh.SetTriangles(triangles, 0, (n - 1) * 6, 0);
        }
    }
}
