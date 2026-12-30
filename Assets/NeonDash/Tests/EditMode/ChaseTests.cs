using NUnit.Framework;

namespace NeonDash.Tests
{
    public class ChaseTests
    {
        static ChaseRules Rules() { var r = new ChaseRules(); r.Begin(); return r; }
        static void Run(ChaseRules r, float seconds, float speed = 12f, bool flying = false, bool running = true) { for (float t = 0f; t < seconds; t += 0.02f) r.Tick(0.02f, speed, flying, running); }

        [Test] public void AtTheStartHeIsRightBehindThenLeaves()
        {
            var r = Rules(); Run(r, r.chase - 0.5f); Assert.AreEqual(r.far, r.Gap, 0.05f); Assert.IsTrue(r.Near);
            Run(r, 5f); Assert.AreEqual(r.away, r.Gap, 0.05f); Assert.IsFalse(r.Near); Run(r, 60f, 26f); Assert.IsFalse(r.Near);
        }

        [Test] public void TheOpeningSceneDoesNotCount() { var r = Rules(); Run(r, 20f, 0f, false, false); Assert.IsTrue(r.Near); Assert.AreEqual(r.far, r.Gap, 0.02f); }

        [Test] public void AHitBringsHimBackForAWhile()
        {
            var r = Rules(); Run(r, 15f); Assert.IsFalse(r.Near); Assert.IsTrue(r.Hit()); Assert.IsTrue(r.Near); Assert.LessOrEqual(r.Gap, r.edge);
            Run(r, 2.5f); Assert.AreEqual(r.Close, r.Gap, 0.05f); Run(r, r.again + 3f); Assert.IsFalse(r.Near);
        }

        [Test] public void EveryHitBringsHimCloser() { var r = Rules(); Run(r, 3f); float a = r.Gap; r.Hit(); Run(r, 2f); float b = r.Gap; r.Hit(); Run(r, 2f); Assert.Less(b, a - 0.2f); Assert.Less(r.Gap, b - 0.2f); }

        [Test] public void TheLastHitIsTheCatch() { var r = Rules(); for (int i = 1; i < r.hits; i++) Assert.IsTrue(r.Hit()); Assert.IsFalse(r.Caught); Assert.IsFalse(r.Hit()); Assert.IsTrue(r.Caught); r.CloseIn(5f, 0.4f); Assert.AreEqual(0.4f, r.Gap, 0.001f); }

        [Test] public void ACleanRunForgives() { var r = Rules(); r.Hit(); Run(r, r.forgive / 12f - 1f); Assert.AreEqual(1, r.Strikes); Run(r, 1.5f); Assert.AreEqual(0, r.Strikes); }

        [Test] public void HeFallsBackWhileTheRunnerFlies() { var r = Rules(); r.Hit(); Run(r, 2f); Run(r, 2f, 12f, true); Assert.IsTrue(r.Gap > r.edge); }

        [Test] public void ANewRunStartsClean() { var r = Rules(); r.Hit(); r.Hit(); r.Hit(); r.Begin(); Assert.AreEqual(0, r.Strikes); Assert.AreEqual(r.start, r.Gap); Assert.IsFalse(r.Caught); }

        [Test] public void TheTrailIsWalkedAtTheSamePlace()
        {
            var t = new RunnerTrail(); Assert.AreEqual(0f, t.At(5f)); for (int i = 0; i <= 600; i++) t.Add(i * 0.2f, i * 0.02f);
            Assert.AreEqual(11.51f, t.At(115.1f), 0.001f); Assert.AreEqual(12f, t.At(500f), 0.001f); t.Clear(); t.Add(0f, 1f); Assert.AreEqual(1f, t.At(-3f));
        }
    }
}
