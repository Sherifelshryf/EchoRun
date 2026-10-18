using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace EchoRun.Tests
{
    public class PowerUpStateTests
    {
        private GameConfig config;
        private PowerUpState state;
        private List<string> events;

        [SetUp]
        public void SetUp()
        {
            config = ScriptableObject.CreateInstance<GameConfig>();
            state = new PowerUpState(config) { UnlockedCount = config.powerUpUnlockOrder.Length };
            state.ResetForRun(3);
            events = new List<string>();
            state.Activated += t => events.Add("+" + t);
            state.Ended += t => events.Add("-" + t);
            state.ShieldGained += () => events.Add("+shield");
            state.ShieldUsed += () => events.Add("-shield");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(config);
        }

        [Test]
        public void ANewTimedPowerUpReplacesTheActiveOne()
        {
            state.Grant(PowerUpType.EchoFreeze);
            state.Grant(PowerUpType.Magnet);
            Assert.AreEqual(PowerUpType.Magnet, state.Active);
            Assert.IsFalse(state.IsActive(PowerUpType.EchoFreeze));
            CollectionAssert.AreEqual(new[] { "+EchoFreeze", "-EchoFreeze", "+Magnet" }, events);
        }

        [Test]
        public void ShieldIsSeparateAndHoldsOneCharge()
        {
            state.Grant(PowerUpType.GhostEcho);
            state.Grant(PowerUpType.Shield);
            state.Grant(PowerUpType.Shield);
            Assert.IsTrue(state.HasShield);
            Assert.IsTrue(state.IsActive(PowerUpType.GhostEcho), "shield does not replace the timed power-up");
            Assert.AreEqual(1, events.FindAll(e => e == "+shield").Count, "only one charge");
        }

        [Test]
        public void ShieldAbsorbsOneHitThenGraceThenNothing()
        {
            Assert.IsFalse(state.TryAbsorbHit(), "no shield, no absorb");
            state.Grant(PowerUpType.Shield);
            Assert.IsTrue(state.TryAbsorbHit());
            Assert.IsFalse(state.HasShield);
            Assert.IsTrue(state.EchoHarmless, "grace period after the shield breaks");
            Assert.IsTrue(state.TryAbsorbHit(), "contact during grace is absorbed");
            state.Tick(config.shieldGraceSeconds + 0.01f);
            Assert.IsFalse(state.TryAbsorbHit(), "after grace, hits count again");
        }

        [Test]
        public void TimedPowerUpsExpire()
        {
            float duration = config.GetPowerUp(PowerUpType.GhostEcho).duration;
            state.Grant(PowerUpType.GhostEcho);
            state.Tick(duration - 0.05f);
            Assert.IsTrue(state.IsActive(PowerUpType.GhostEcho));
            state.Tick(0.1f);
            Assert.IsFalse(state.HasActive);
            Assert.Contains("-GhostEcho", events);
        }

        [Test]
        public void MeterGrantsShieldAndPausesWhileOneIsHeld()
        {
            state.AddMeterCell();
            state.AddMeterCell();
            Assert.IsFalse(state.HasShield);
            state.AddMeterCell();
            Assert.IsTrue(state.HasShield);
            Assert.AreEqual(0, state.MeterCells);
            state.AddMeterCell();
            state.AddMeterCell();
            Assert.AreEqual(0, state.MeterCells, "meter doesn't fill while a shield is held");
        }

        [Test]
        public void MeterDoesNothingBeforeTheShieldIsUnlocked()
        {
            state.UnlockedCount = 0;
            for (int i = 0; i < 10; i++)
            {
                state.AddMeterCell();
            }

            Assert.IsFalse(state.HasShield);
            Assert.AreEqual(0, state.MeterCells);
        }

        [Test]
        public void RandomPickUsesOnlyUnlockedTimedPowerUpsAndSkipsTheActiveOne()
        {
            var rng = new System.Random(1);
            state.UnlockedCount = 0;
            Assert.IsFalse(state.TryPickTimed(rng, out _), "nothing unlocked");

            state.UnlockedCount = 1; // Shield only: never offered as an orb
            Assert.IsFalse(state.TryPickTimed(rng, out _));

            state.UnlockedCount = 2; // + Echo Freeze
            Assert.IsTrue(state.TryPickTimed(rng, out PowerUpType only));
            Assert.AreEqual(PowerUpType.EchoFreeze, only);
            state.Grant(PowerUpType.EchoFreeze);
            Assert.IsFalse(state.TryPickTimed(rng, out _), "the active one isn't offered again");

            state.UnlockedCount = config.powerUpUnlockOrder.Length;
            var seen = new HashSet<PowerUpType>();
            for (int i = 0; i < 500; i++)
            {
                Assert.IsTrue(state.TryPickTimed(rng, out PowerUpType t));
                Assert.AreNotEqual(PowerUpType.Shield, t);
                Assert.AreNotEqual(PowerUpType.EchoFreeze, t);
                seen.Add(t);
            }

            Assert.AreEqual(config.powerUpUnlockOrder.Length - 2, seen.Count, "every other timed power-up can appear");
        }

        [Test]
        public void ScoreDoubleDoublesAndResetClearsEverything()
        {
            Assert.AreEqual(1, state.ScoreMultiplier);
            state.Grant(PowerUpType.ScoreDouble);
            state.Grant(PowerUpType.Shield);
            Assert.AreEqual(2, state.ScoreMultiplier);
            state.ResetForRun(5);
            Assert.AreEqual(1, state.ScoreMultiplier);
            Assert.IsFalse(state.HasShield);
            Assert.AreEqual(5, state.MeterTarget);
        }
    }
}
