using NUnit.Framework;
using UnityEngine;

namespace NeonDash.Tests
{
    public sealed class RunnerLogicTests
    {
        static void Run(LaneMover m, float seconds) { for (float t = 0; t < seconds; t += 1f / 60f) m.Tick(1f / 60f); }

        [Test] public void ReachesExactLaneCentre()
        {
            var m = new LaneMover(2.5f, 0.2f);
            Assert.IsTrue(m.Shift(1)); Run(m, 0.3f);
            Assert.AreEqual(2.5f, m.X, 1e-5f); Assert.AreEqual(0f, m.Velocity, 1e-5f);
        }

        [Test] public void CannotLeaveOuterLanes()
        {
            var m = new LaneMover(2.5f, 0.2f);
            m.Shift(-1); Assert.IsFalse(m.Shift(-1)); Run(m, 0.5f);
            Assert.AreEqual(-1, m.Lane); Assert.AreEqual(-2.5f, m.X, 1e-5f);
        }

        [Test] public void DoubleTapCrossesTwoLanesWithoutOvershoot()
        {
            var m = new LaneMover(2.5f, 0.2f);
            m.Shift(-1); Run(m, 0.5f);
            m.Shift(1); m.Tick(0.05f); Assert.IsTrue(m.Shift(1));
            float last = m.X;
            for (int i = 0; i < 40; i++) { m.Tick(1f / 60f); Assert.GreaterOrEqual(m.X, last - 1e-5f); Assert.LessOrEqual(m.X, 2.5f + 1e-5f); last = m.X; }
            Assert.AreEqual(2.5f, m.X, 1e-5f);
        }

        [Test] public void MoveIsFrameRateIndependent()
        {
            var a = new LaneMover(2.5f, 0.2f); var b = new LaneMover(2.5f, 0.2f);
            a.Shift(1); b.Shift(1);
            for (int i = 0; i < 12; i++) a.Tick(0.01f);
            for (int i = 0; i < 3; i++) b.Tick(0.04f);
            Assert.AreEqual(a.X, b.X, 1e-4f);
        }

        [Test] public void SpeedRisesAndStaysUnderMaximum()
        {
            var c = ScriptableObject.CreateInstance<RunnerConfig>();
            Assert.AreEqual(c.startSpeed, c.SpeedAt(0f), 1e-4f);
            float last = 0f;
            for (float d = 0; d < 20000; d += 250) { float s = c.SpeedAt(d); Assert.Greater(s, last - 1e-4f); Assert.LessOrEqual(s, c.maxSpeed); last = s; }
            Object.DestroyImmediate(c);
        }

        [TestCase(-80, 10, RunnerCommand.Left)] [TestCase(80, -10, RunnerCommand.Right)]
        [TestCase(5, 80, RunnerCommand.Jump)] [TestCase(-5, -80, RunnerCommand.Slide)] [TestCase(10, 10, RunnerCommand.None)]
        public void SwipeDirections(float x, float y, RunnerCommand expected)
        {
            var s = new SwipeDetector(); s.Begin(new Vector2(300, 300));
            Assert.AreEqual(expected, s.Move(new Vector2(300 + x, 300 + y), 50f));
        }

        [Test] public void OneSwipeGivesOneCommand()
        {
            var s = new SwipeDetector(); s.Begin(Vector2.zero);
            Assert.AreEqual(RunnerCommand.Right, s.Move(new Vector2(60, 0), 50f));
            Assert.AreEqual(RunnerCommand.None, s.Move(new Vector2(400, 0), 50f));
        }
    }
}
