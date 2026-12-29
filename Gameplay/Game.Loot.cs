using GoldFever.Audio;
using GoldFever.Core;
using GoldFever.World;
using System.Windows.Media;

namespace GoldFever.Gameplay;

public sealed partial class Game
{
    // ------------------------------------------------------------------ dropped loot

    private void UpdateDrops(double dt)
    {
        Miner m = Miner;
        for (int i = Drops.Count - 1; i >= 0; i--)
        {
            DroppedItem d = Drops[i];
            d.Age += dt;
            if (!d.Settled)
            {
                d.VY += 980 * dt;
                if (d.VY > 700) d.VY = 700;
                d.Y += d.VY * dt;
                int col = (int)Math.Floor(d.X / C.TS);
                int row = (int)Math.Floor(d.Y / C.TS);
                if (World.BlocksFall(col, row))
                {
                    d.Y = row * C.TS;
                    if (d.VY > 260)
                    {
                        d.VY = -d.VY * 0.32;
                    }
                    else
                    {
                        d.VY = 0;
                        d.Settled = true;
                        d.RestY = d.Y;
                    }
                }
                if (d.Y > MineWorld.H * C.TS) { Drops.RemoveAt(i); continue; }
            }

            bool near = Math.Abs(d.X - m.X) < 25 && d.Y > m.Top - 8 && d.Y < m.Bottom + 24;
            if (!near) continue;
            if (Pack.CanAdd(d.Kind))
            {
                Pack.Add(d.Kind);
                Drops.RemoveAt(i);
                OnCollected(d.Kind, d.X, d.Y);
            }
            else if (_fullMsgCooldown <= 0)
            {
                _fullMsgCooldown = 3.0;
                ShowToast("Backpack full — loot stays put; sell supplies at the store to make room", 2.0);
                PlaySound(SfxCue.BackpackFull, 0.6);
            }
        }
    }

    private void OnCollected(ItemKind kind, double x, double y)
    {
        ItemInfo info = Items.Get(kind);
        Floater("+" + info.Name, x, y - 18, Color.FromRgb(info.Tint.r, info.Tint.g, info.Tint.b));
        for (int i = 0; i < 5; i++)
        {
            SpawnParticle(x, y - 10, (float)(_rng.NextDouble() * 90 - 45), (float)(-60 - _rng.NextDouble() * 60),
                0.38, 3.4, info.Tint.r, info.Tint.g, info.Tint.b, 3);
        }
        // the richer the find, the higher the chime: a coal nugget and a diamond do not sound alike
        double pitch = C.Clamp(Math.Log(1 + info.Value / 8.0) * 1.6, -2.0, 6.0);
        PlaySound(SfxCue.Pickup, 0.7, pitch);
        if (info.IsSupply) return;
        if (Discovered.Add(kind))
        {
            PlaySound(SfxCue.Discovery, 0.85);
            switch (kind)
            {
                case ItemKind.Coal:
                    ShowToast("Coal! TNT is now sold at the store.", 3.0);
                    break;
                case ItemKind.Silver:
                    ShowToast("Silver! The store now sells a mine water pump.", 3.0);
                    break;
                default:
                    if (info.Epic) ShowToast($"Epic treasure! {info.Name} — ${info.Value} at the trading post", 2.8);
                    break;
            }
        }
    }
}
