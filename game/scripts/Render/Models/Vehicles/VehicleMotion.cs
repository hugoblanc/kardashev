using Godot;

namespace Kardashev.Client.Render.Models;

/// <summary>Motion shared by the vehicles: gun recoil, the hull rocking away from the shot, gallery timing.</summary>
public static class VehicleMotion
{
    /// <summary>
    /// A shot read from <see cref="ModelState.SinceShot"/>: the barrel kicks back fast and creeps forward again,
    /// the hull rocks back (nose up on the side of the shot) and settles with a damped bounce.
    /// </summary>
    public sealed record Recoil(float Distance, float Rock, float Kick = 0.03f, float Return = 0.45f)
    {
        public float Slide(float since)
        {
            if (since < Kick) return Distance * since / Kick;
            float back = 1f - (since - Kick) / Return;
            return back > 0f ? Distance * back * back : 0f;
        }

        /// <summary>Rotation of the whole vehicle for a gun pointing at <paramref name="gunYaw"/> (radians, model frame).</summary>
        public Quaternion Tilt(float since, float gunYaw)
        {
            float angle = Angle(since);
            if (Mathf.Abs(angle) < 1e-4f) return Quaternion.Identity;
            return new Quaternion(new Vector3(Mathf.Sin(gunYaw), 0, Mathf.Cos(gunYaw)), angle);
        }

        /// <summary>Height to lift the vehicle by so that its low end, <paramref name="halfLength"/> from the centre, stays on the ground.</summary>
        public float Lift(float since, float halfLength) => Mathf.Abs(Mathf.Sin(Angle(since))) * halfLength;

        private float Angle(float since) => since < Kick ? Rock * since / Kick
            : Rock * Mathf.Exp(-(since - Kick) * 6f) * Mathf.Cos((since - Kick) * 14f);
    }

    /// <summary>
    /// <see cref="ModelState.SinceShot"/> moves in whole simulation ticks (50 ms), longer than the recoil kick.
    /// Once it has been seen to change (a match, not a frozen gallery pose), this fills the gap with the frame clock.
    /// </summary>
    public sealed class ShotClock
    {
        private const float Tick = 0.05f;
        private float _last = -1f, _sub;
        private bool _live;

        public float Read(in ModelState s)
        {
            if (_last >= 0f && s.SinceShot != _last) { _live = true; _sub = 0f; }
            else _sub += s.Dt;
            _last = s.SinceShot;
            return _live ? s.SinceShot + Mathf.Min(_sub, Tick) : s.SinceShot;
        }
    }

    /// <summary>Duration of one cleat pitch at <paramref name="worldSpeed"/>: the gallery shows four instants a quarter pitch apart.</summary>
    public static float TreadPeriod(float pitch, float worldSpeed) => pitch * EntityVisual.UnitScale / worldSpeed;
}
