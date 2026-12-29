using UnityEngine;

namespace NeonDash
{
    public enum RunnerCommand { None, Left, Right, Jump, Slide }

    /// <summary>Turns one finger's path into at most one command, fired as soon as the threshold is crossed.</summary>
    public sealed class SwipeDetector
    {
        Vector2 start;
        bool armed;

        public void Begin(Vector2 position) { start = position; armed = true; }
        public void End() => armed = false;

        public RunnerCommand Move(Vector2 position, float threshold)
        {
            if (!armed) return RunnerCommand.None;
            Vector2 d = position - start;
            if (d.sqrMagnitude < threshold * threshold) return RunnerCommand.None;
            armed = false;
            if (Mathf.Abs(d.x) > Mathf.Abs(d.y)) return d.x < 0f ? RunnerCommand.Left : RunnerCommand.Right;
            return d.y > 0f ? RunnerCommand.Jump : RunnerCommand.Slide;
        }
    }
}
