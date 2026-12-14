using MultiverseArcade.Syafiq.SkyJump;
using UnityEngine;

namespace MultiverseArcade.Tests
{
    /// <summary>
    /// Pemain otomatis Lompat Awan. Hanya memakai kemampuan yang dimiliki pemain asli (arah kiri/kanan),
    /// jadi bila ia bisa naik, susunan pijakannya memang bisa dilewati.
    /// </summary>
    public class SkyJumpAutopilot
    {
        private readonly SkyJumpGame _game;
        private float _pace;

        public SkyJumpAutopilot(SkyJumpGame game)
        {
            _game = game;
            game.Jumper.Bounced += p => _pace = p.TopY;
        }

        public void Steer()
        {
            JumperController nimbo = _game.Jumper;
            Vector3 pos = nimbo.transform.position;
            float g = SkyJumpRules.Gravity(_pace);
            float run = SkyJumpRules.RunSpeed(_pace);

            Platform best = null;
            foreach (Platform p in _game.Spawner.Platforms)
            {
                if (!p.Solid) continue;
                float root = nimbo.Velocity.y * nimbo.Velocity.y + 2f * g * (pos.y - p.TopY);
                if (root < 0f || (nimbo.Velocity.y <= 0f && pos.y < p.TopY)) continue;
                float time = (nimbo.Velocity.y + Mathf.Sqrt(root)) / g;
                float distance = Mathf.Abs(p.CenterX - pos.x) - p.HalfWidth * 0.5f;
                if (distance > run * (time - 0.1f)) continue;
                if (best == null || p.TopY > best.TopY) best = p;
            }
            float target = best != null ? best.CenterX : 0f;
            nimbo.SteerOverride = Mathf.Clamp((target - pos.x) / (run * 0.08f), -1f, 1f);
        }
    }
}
