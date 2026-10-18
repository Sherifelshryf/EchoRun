using UnityEngine;
using UnityEngine.InputSystem;

namespace EchoRun.Tests
{
    /// <summary>
    /// Base for PlayMode tests that drive virtual input devices. Caps the frame rate at 60 fps: in batch mode the
    /// frame rate is otherwise uncapped (thousands of fps), and the Input System test runtime advances its clock
    /// by a fixed step per frame, so it races ahead of real time and queued device events can stop being applied.
    /// Capping also makes the tests closer to device frame timing.
    /// </summary>
    public abstract class GameInputTestFixture : InputTestFixture
    {
        private int previousTargetFrameRate;
        private int previousVSyncCount;

        public override void Setup()
        {
            base.Setup();
            previousTargetFrameRate = Application.targetFrameRate;
            previousVSyncCount = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
        }

        public override void TearDown()
        {
            Application.targetFrameRate = previousTargetFrameRate;
            QualitySettings.vSyncCount = previousVSyncCount;
            base.TearDown();
        }
    }
}
