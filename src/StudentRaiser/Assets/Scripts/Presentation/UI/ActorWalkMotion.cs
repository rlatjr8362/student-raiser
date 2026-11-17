using System;

namespace StudentRaiser
{
    public enum ActorWalkRig { Student, David, Michelangelo, Oppenheimer, Einstein, SmallWalker, Hopping, Flying }

    public readonly struct WalkOffset
    {
        public readonly float X, Y;
        public WalkOffset(float x, float y) { X = x; Y = y; }
    }

    // Texture-space limb deformation. The head/torso and gameplay transforms remain anchored.
    public static class ActorWalkMotion
    {
        public static WalkOffset Evaluate(float x, float y, double phase, ActorWalkRig rig)
            => EvaluateSwing(x, y, (float)Math.Sin(phase), rig);

        internal static WalkOffset EvaluateSwing(float x, float y, float swing, ActorWalkRig rig)
        {
            if (rig == ActorWalkRig.Hopping)
                return new WalkOffset((x - .5f) * Math.Max(0f, -swing) * .045f,
                    Math.Max(0f, swing) * .055f - y * Math.Max(0f, -swing) * .025f);
            if (rig == ActorWalkRig.Flying)
                return new WalkOffset((x - .5f) * swing * .035f, swing * .023f * (1f + Math.Abs(x - .5f)));
            float hip = .34f, leftHip = .42f, rightHip = .59f, leftFoot = .27f, rightFoot = .73f;
            switch (rig)
            {
                case ActorWalkRig.Student: leftFoot = .21f; rightFoot = .72f; leftHip = .40f; rightHip = .58f; break;
                case ActorWalkRig.David: hip = .39f; leftHip = .49f; rightHip = .67f; leftFoot = .33f; rightFoot = .79f; break;
                case ActorWalkRig.Michelangelo: hip = .23f; leftHip = .38f; rightHip = .62f; leftFoot = .31f; rightFoot = .65f; break;
                case ActorWalkRig.Oppenheimer: hip = .43f; leftHip = .49f; rightHip = .60f; leftFoot = .37f; rightFoot = .62f; break;
                case ActorWalkRig.Einstein: hip = .36f; leftHip = .45f; rightHip = .64f; leftFoot = .28f; rightFoot = .79f; break;
            }
            var t = Clamp(y / hip);
            var lower = 1f - Smooth(t);
            var width = .18f - t * .075f;
            var left = lower * Band(x - (leftFoot + (leftHip - leftFoot) * t), width);
            var right = lower * Band(x - (rightFoot + (rightHip - rightFoot) * t), width);
            var sum = Math.Max(1f, left + right);
            left /= sum;
            right /= sum;
            var dx = .047f * swing * (left - right);
            var dy = .045f * (Math.Max(0f, swing) * left + Math.Max(0f, -swing) * right);
            // Light counter-swing of the student's free arms, without moving the face or pencil tip.
            if (rig == ActorWalkRig.Student && y > .42f && y < .70f)
                dy -= swing * .009f * Math.Sign(x - .5f) * Band(y - .55f, .13f)
                    * Clamp((Math.Abs(x - .5f) - .2f) / .18f);
            return new WalkOffset(dx, dy);
        }

        private static float Clamp(float value) => Math.Max(0f, Math.Min(1f, value));
        private static float Smooth(float value) => value * value * (3f - 2f * value);
        private static float Band(float distance, float width)
            => 1f - Smooth(Clamp((Math.Abs(distance) / width - .55f) / .45f));
    }
}
