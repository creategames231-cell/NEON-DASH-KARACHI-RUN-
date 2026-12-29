using UnityEngine;

namespace NeonDash
{
    public enum VerticalPhase { Ground, Air, Slide }

    /// <summary>Jump and slide. Plain class, so it can be tested without a scene.</summary>
    public sealed class VerticalMover
    {
        readonly float gravity, launch, slideTime, buffer;
        float velocity, slideLeft, jumpWish, slideWish;

        public VerticalMover(float jumpHeight, float jumpTime, float slideTime, float buffer)
        {
            gravity = 8f * jumpHeight / (jumpTime * jumpTime);
            launch = gravity * jumpTime * 0.5f;
            this.slideTime = slideTime; this.buffer = buffer;
        }

        public VerticalPhase Phase { get; private set; }
        public float Y { get; private set; }

        /// <summary>From the ground or out of a slide. Pressed just before landing, it fires on landing.</summary>
        public void Jump()
        {
            if (Phase == VerticalPhase.Air) { jumpWish = buffer; slideWish = 0f; return; }
            Phase = VerticalPhase.Air; velocity = launch; slideLeft = 0f;
        }

        /// <summary>On the ground: slide. In the air: drop fast and slide on landing.</summary>
        public void Slide()
        {
            if (Phase == VerticalPhase.Air) { velocity = Mathf.Min(velocity, -launch * 1.6f); slideWish = 1f; jumpWish = 0f; return; }
            Phase = VerticalPhase.Slide; slideLeft = slideTime;
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            jumpWish -= dt;
            if (Phase == VerticalPhase.Air)
            {
                Y += velocity * dt - 0.5f * gravity * dt * dt;
                velocity -= gravity * dt;
                if (Y > 0f || velocity > 0f) return;
                Y = 0f; velocity = 0f; Phase = VerticalPhase.Ground;
                if (slideWish > 0f) { slideWish = 0f; Slide(); }
                else if (jumpWish > 0f) { jumpWish = 0f; Jump(); }
            }
            else if (Phase == VerticalPhase.Slide && (slideLeft -= dt) <= 0f) Phase = VerticalPhase.Ground;
        }
    }
}
