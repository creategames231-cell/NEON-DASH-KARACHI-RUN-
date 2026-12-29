using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace NeonDash
{
    /// <summary>Keyboard and touch both end up as the same <see cref="RunnerCommand"/>s.</summary>
    [DefaultExecutionOrder(-50)]
    public sealed class RunnerInput : MonoBehaviour
    {
        [SerializeField, Range(0.02f, 0.2f), Tooltip("Swipe length as a share of the shorter screen side.")] float swipeShare = 0.06f;

        public event Action<RunnerCommand> Command;
        public event Action PausePressed;
        readonly SwipeDetector swipe = new SwipeDetector();

        void Update()
        {
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.escapeKey.wasPressedThisFrame) PausePressed?.Invoke();
                if (k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame) Send(RunnerCommand.Left);
                if (k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame) Send(RunnerCommand.Right);
                if (k.spaceKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame) Send(RunnerCommand.Jump);
                if (k.sKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame) Send(RunnerCommand.Slide);
            }

            var t = Touchscreen.current?.primaryTouch;
            if (t == null) return;
            if (t.press.wasPressedThisFrame) swipe.Begin(t.position.ReadValue());
            if (t.press.isPressed) Send(swipe.Move(t.position.ReadValue(), Mathf.Min(Screen.width, Screen.height) * swipeShare));
            if (t.press.wasReleasedThisFrame) swipe.End();
        }

        public void Send(RunnerCommand command) { if (command != RunnerCommand.None) Command?.Invoke(command); }
    }
}
