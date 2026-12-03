using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Terraria;
using TerrariaApi.Server;
using TShockAPI;

namespace CustomBossProjectiles
{
    public class AttackConfig
    {
        public int ProjectileID { get; set; } = 874;
        public int Damage { get; set; } = 120;
        public float Speed { get; set; } = 14f;
        public int CooldownTicks { get; set; } = 180; // 60 ticks = 1 segundo
        public int Count { get; set; } = 5; // Cantidad de proyectiles por ráfaga
        public float SpreadDegrees { get; set; } = 12f; // Ángulo entre proyectiles
        public float Ai0 { get; set; } = 0.98f; // 0.98 = Rojo sangre en proyectiles de Emperatriz
        public bool AimAtPlayer { get; set; } = true;
    }

    public class BossEntry
    {
        public string Name { get; set; } = "Moon Lord";
        public int NpcID { get; set; } = 398;
        public List<AttackConfig> ExtraAttacks { get; set; } = new List<AttackConfig>();
    }

    public class PluginConfig
    {
        public List<BossEntry> Bosses { get; set; } = new List<BossEntry>();
    }

    [ApiVersion(2, 1)]
    public class CustomBossPlugin : TerrariaPlugin
    {
        public override string Name => "CustomBossProjectiles";
        public override Version Version => new Version(1, 0, 0);
        public override string Author => "CaosServer";

        private PluginConfig config;
        private string configPath => Path.Combine(TShock.SavePath, "CustomBossProjectiles.json");
        private Dictionary<string, int> timers = new Dictionary<string, int>();

        public CustomBossPlugin(Main game) : base(game) { }

        public override void Initialize()
        {
            LoadConfig();
            ServerApi.Hooks.GameUpdate.Register(this, OnUpdate);
            Commands.ChatCommands.Add(new Command("tshock.admin", ReloadCmd, "reloadbosses"));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                ServerApi.Hooks.GameUpdate.Deregister(this, OnUpdate);
            base.Dispose(disposing);
        }

        private void ReloadCmd(CommandArgs args)
        {
            LoadConfig();
            args.Player.SendSuccessMessage("Configuración de ataques de jefes recargada.");
        }

        private void LoadConfig()
        {
            if (!File.Exists(configPath))
            {
                config = new PluginConfig
                {
                    Bosses = new List<BossEntry>
                    {
                        new BossEntry
                        {
                            Name = "Moon Lord (Corazón) - Ataques Emperatriz Rojo Sangre",
                            NpcID = 398,
                            ExtraAttacks = new List<AttackConfig>
                            {
                                new AttackConfig
                                {
                                    ProjectileID = 874, // Lanza Etérea
                                    Damage = 130,
                                    Speed = 15f,
                                    CooldownTicks = 180,
                                    Count = 5,
                                    SpreadDegrees = 10f,
                                    Ai0 = 0.98f, // Rojo sangre
                                    AimAtPlayer = true
                                },
                                new AttackConfig
                                {
                                    ProjectileID = 873, // Perno Prismático
                                    Damage = 110,
                                    Speed = 11f,
                                    CooldownTicks = 240,
                                    Count = 8,
                                    SpreadDegrees = 45f, // Círculo completo (8 * 45 = 360)
                                    Ai0 = 0.98f, // Rojo sangre
                                    AimAtPlayer = false
                                }
                            }
                        }
                    }
                };
                File.WriteAllText(configPath, JsonConvert.SerializeObject(config, Formatting.Indented));
            }
            else
            {
                config = JsonConvert.DeserializeObject<PluginConfig>(File.ReadAllText(configPath));
            }
        }

        private void OnUpdate(EventArgs args)
        {
            if (config?.Bosses == null) return;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active) continue;

                foreach (var boss in config.Bosses)
                {
                    if (npc.type != boss.NpcID) continue;

                    for (int a = 0; a < boss.ExtraAttacks.Count; a++)
                    {
                        var atk = boss.ExtraAttacks[a];
                        string key = $"{i}_{a}";
                        if (!timers.ContainsKey(key)) timers[key] = 0;

                        timers[key]++;
                        if (timers[key] < atk.CooldownTicks) continue;
                        timers[key] = 0;

                        Player target = Main.player[npc.target];
                        if (target == null || !target.active) continue;

                        Vector2 baseDir = atk.AimAtPlayer
                            ? Vector2.Normalize(target.Center - npc.Center) * atk.Speed
                            : new Vector2(0, -atk.Speed);

                        float startAngle = -((atk.Count - 1) * atk.SpreadDegrees) / 2f;

                        for (int c = 0; c < atk.Count; c++)
                        {
                            float angle = startAngle + (c * atk.SpreadDegrees);
                            Vector2 velocity = baseDir.RotatedBy(MathHelper.ToRadians(angle));
                            float ai1 = (atk.ProjectileID == 874) ? velocity.ToRotation() : 0f;

                            int projId = Projectile.NewProjectile(
                                npc.GetSpawnSource_ForProjectile(),
                                npc.Center,
                                velocity,
                                atk.ProjectileID,
                                atk.Damage,
                                0f,
                                Main.myPlayer,
                                atk.Ai0,
                                ai1
                            );

                            NetMessage.SendData((int)PacketTypes.ProjectileNew, -1, -1, null, projId);
                        }
                    }
                }
            }
        }
    }
}
