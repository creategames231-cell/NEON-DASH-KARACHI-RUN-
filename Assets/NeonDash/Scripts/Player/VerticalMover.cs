using UnityEngine;

namespace NeonDash
{
    public enum VerticalPhase { Ground, Air, Slide, Fly }

    /// <summary>Jump and slide. Plain class, so it can be tested without a scene.</summary>
    public sealed class VerticalMover
    {
        readonly float gravity, launch, slideTime, buffer;
        float velocity, slideLeft, jumpWish, slideWish, flyHeight;

        public VerticalMover(float jumpHeight, float jumpTime, float slideTime, float buffer)
        {
            gravity = 8f * jumpHeight / (jumpTime * jumpTime);
            launch = gravity * jumpTime * 0.5f;
            this.slideTime = slideTime; this.buffer = buffer;
        }

        public VerticalPhase Phase { get; private set; }
        public float Y { get; private set; }
        /// <summary>How far through the jump: 0 at take-off, 0.5 at the top, 1 at landing. Read from the speed, so it also fits a drop from flight.</summary>
        public float AirProgress => Mathf.Clamp01(0.5f - 0.5f * velocity / launch);

        /// <summary>Seconds into the slide.</summary>
        public float SlideTime => slideTime - slideLeft;
        /// <summary>Falling fast into a slide that was asked for in the air.</summary>
        public bool Diving => Phase == VerticalPhase.Air && slideWish > 0f;

        /// <summary>From the ground or out of a slide. Pressed just before landing, it fires on landing.</summary>
        public void Jump()
        {
            if (Phase == VerticalPhase.Fly) return;
            if (Phase == VerticalPhase.Air) { jumpWish = buffer; slideWish = 0f; return; }
            Phase = VerticalPhase.Air; velocity = launch; slideLeft = 0f;
        }

        /// <summary>On the ground: slide. In the air: drop fast and slide on landing.</summary>
        public void Slide()
        {
            if (Phase == VerticalPhase.Fly) return;
            if (Phase == VerticalPhase.Air) { velocity = Mathf.Min(velocity, -launch * 1.6f); slideWish = 1f; jumpWish = 0f; return; }
            Phase = VerticalPhase.Slide; slideLeft = slideTime;
        }

        /// <summary>Rise to a height and stay there until <see cref="Drop"/>.</summary>
        public void Fly(float height) { Phase = VerticalPhase.Fly; flyHeight = height; slideLeft = jumpWish = slideWish = 0f; velocity = Mathf.Max(velocity, 0f); }
        public void Drop() { if (Phase == VerticalPhase.Fly) { Phase = VerticalPhase.Air; velocity = 0f; } }
        public void Land() { Phase = VerticalPhase.Ground; Y = velocity = slideLeft = jumpWish = slideWish = 0f; }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            jumpWish -= dt;
            if (Phase == VerticalPhase.Fly) { Y = Mathf.SmoothDamp(Y, flyHeight, ref velocity, 0.28f, Mathf.Infinity, dt); return; }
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
