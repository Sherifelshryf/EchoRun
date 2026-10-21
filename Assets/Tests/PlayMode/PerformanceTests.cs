using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace EchoRun.Tests
{
    /// <summary>
    /// Steady-state play must not allocate managed memory every frame (garbage collection causes hitches on phones).
    /// Counts GC.Alloc samples on the main thread with the profiler recorder.
    /// </summary>
    public class PerformanceTests
    {
        private const int Frames = 240;

        private GameManager game;

        private IEnumerator LoadGame()
        {
            yield return SceneManager.LoadSceneAsync("Game", LoadSceneMode.Single);
            yield return null;
            game = Object.FindAnyObjectByType<GameManager>();
            Assert.IsTrue(game != null && game.enabled);
            game.PowerUpsEnabled = false;
            game.EchoCollisionEnabled = false;
        }

        [TearDown]
        public void ResetMode()
        {
            ProgressStore.SelectedMode = (int)GameMode.Classic;
        }

        private static IEnumerator CountAllocatingFrames(int[] result)
        {
            Recorder recorder = Recorder.Get("GC.Alloc");
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            yield return null;
            int allocatingFrames = 0;
            int allocations = 0;
            for (int i = 0; i < Frames; i++)
            {
                yield return null;
                int count = recorder.sampleBlockCount;
                if (count > 0)
                {
                    allocatingFrames++;
                    allocations += count;
                }
            }

            recorder.enabled = false;
            result[0] = allocatingFrames;
            result[1] = allocations;
        }

        /// <summary>
        /// The Editor and test runner allocate a little every frame on their own (about 10 per frame here), so each
        /// test first measures an empty scene and only counts what the game adds on top.
        /// </summary>
        private static IEnumerator Baseline(int[] result)
        {
            Scene loaded = SceneManager.GetActiveScene();
            Scene empty = SceneManager.CreateScene("AllocationBaseline");
            SceneManager.SetActiveScene(empty);
            yield return SceneManager.UnloadSceneAsync(loaded);
            yield return null;
            yield return CountAllocatingFrames(result);
        }

        private IEnumerator MeasureGame(string label, int[] baseline)
        {
            var result = new int[2];
            yield return CountAllocatingFrames(result);
            int extra = result[1] - baseline[1];
            Debug.Log($"[PerformanceTests] {label}: {result[1]} allocations in {Frames} frames, empty-scene baseline {baseline[1]}, game adds {extra}.");
            Assert.LessOrEqual(extra, Frames / 20, "the game itself must allocate at most once every 20 frames (new score or clock strings)");
        }

        [UnityTest]
        public IEnumerator ClassicPlayDoesNotAllocateEveryFrame()
        {
            var baseline = new int[2];
            yield return Baseline(baseline);
            yield return LoadGame();
            game.StartRun();

            // Past the echo's arrival, with the HUD timer, route line, echo and spawner all running.
            yield return new WaitUntil(() => game.ElapsedTime > game.Config.echoDelay + 1f);
            yield return MeasureGame("Classic", baseline);
        }

        [UnityTest]
        public IEnumerator PrismColourDoesNotAllocateEveryFrame()
        {
            string profile = ProfileStore.Snapshot();
            try
            {
                CosmeticItem prism = CosmeticCatalog.Get("color.prism");
                ProfileStore.Grant(prism);
                ProfileStore.Equip(prism);
                var baseline = new int[2];
                yield return Baseline(baseline);
                yield return LoadGame();
                game.StartRun();
                yield return new WaitUntil(() => game.ElapsedTime > 1f);
                yield return MeasureGame("Classic, Prism colour", baseline);
            }
            finally
            {
                ProfileStore.Restore(profile);
            }
        }

        [UnityTest]
        public IEnumerator SwarmWithManyEchoesDoesNotAllocateEveryFrame()
        {
            var baseline = new int[2];
            yield return Baseline(baseline);
            yield return LoadGame();
            game.SetGameMode(GameMode.Swarm);
            game.StartRun();
            for (int i = 0; i < 10; i++)
            {
                foreach (Collectible cell in game.Collectibles.EnergyCells)
                {
                    if (cell.IsActive)
                    {
                        cell.Despawn();
                    }
                }

                game.Collectibles.SpawnAt(CollectibleType.EnergyCell, game.Player.Position, game.ElapsedTime);
                yield return new WaitForSeconds(0.25f);
            }

            yield return new WaitUntil(() => game.Swarm.ActiveCount == 10);
            yield return MeasureGame("Swarm (10 echoes)", baseline);
        }
    }
}
