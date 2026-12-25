using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Items;
using fisola.Content.Skill;

namespace fisola.Content.Projectiles
{
    // ===== 우클릭 기능의 수치 (60틱 = 1초) =====
    // 우클릭은 에너지를 쓰지 않으며, 차징 시간으로 균형을 잡았습니다.
    public static class SerpentAlt
    {
        // 검은 레벨 9부터 검기가 늘어 크게 강해지므로, 총의 연사와 소환수도 같은 때에 강해지게 맞춤
        public static float Growth(int level) => level >= 9 ? 1f : 0.7f;

        // 검: 차징 후 거대 물결 검기 (검기 개수 증가 효과는 받지 않음, 항상 1개)
        public const int WaveChargeTicks = 72;        // 1.2초
        public const float WaveDamageRatio = 5f;      // 무기 공격력의 500% (큰 검기는 200%)
        public const int WaveCooldown = 0;            // 재사용 대기시간 없음
        public const float WaveSpeed = 13f;
        public const float WaveScale = 1f;            // 그림 크기 배율

        // 총: 차징(장전) 후 좌클릭을 누르는 동안 큰 탄 연사
        public const int GunChargeTicks = 60;         // 1초
        public const int BarrageInterval = 6;         // 6틱마다 1발 = 초당 10발
        public const int BarrageTicks = 120;          // 최대 2초
        const float BarrageDamageRatio = 1.7f;        // 발당 무기 공격력의 170% (레벨 9 이후)
        public static float BarrageRatio(int level) => BarrageDamageRatio * Growth(level);
        public const float BarrageSpeed = 17f;
        public const int BarrageCooldown = 0;         // 재사용 대기시간 없음

        // 지팡이: 캐스팅 후 누르는 동안 레이저
        public const int LaserCastTicks = 40;         // 약 0.7초
        public const float LaserDamageRatio = 0.9f;   // 한 번 맞을 때 무기 공격력의 90% (검의 우클릭과 비슷한 초당 피해)
        public const int LaserHitCooldown = 10;       // 같은 적을 10틱마다 (초당 6회)
        public const int LaserManaCost = 5;           // 이만큼을
        public const int LaserManaInterval = 12;      // 12틱마다 소모 (초당 25)
        public const float LaserMaxLength = 1000f;
        public const float LaserTurnSpeed = 0.07f;    // 한 틱에 돌아가는 최대 각도 (라디안)

        // 삼지창: 채찍
        public const float WhipDamageRatio = 1.2f;
        public const float WhipBaseReach = 240f;      // 레벨 1 사거리 = 가죽 채찍과 비슷
        public const float WhipReachPerLevel = 0.08f; // 레벨당 사거리 +8%
        public const float WhipMaxRangeMult = 2.0f;   // 사거리 최대 2배
        public const float WhipLengthMul = 1.8f;      // 모든 레벨에서 채찍 길이 배율 (위 레벨 배율에 곱해짐)
        public const float WhipTagBonus = 0.15f;      // 채찍에 맞은 적에게 소환수 피해 +15%
        public const int WhipTagTicks = 240;          // 4초
        public static float WhipRangeMult(int level) => Math.Min(1f + (level - 1) * WhipReachPerLevel, WhipMaxRangeMult);
    }

    // 재사용 대기시간과 총의 장전 상태
    public class SerpentAltPlayer : ModPlayer
    {
        public int Cooldown;
        public bool GunLoaded;

        public override void PostUpdate()
        {
            if (Cooldown > 0)
                Cooldown--;

            if (!GunLoaded)
                return;

            // 총을 내려놓으면 장전이 풀림
            if (!SerpentForm.Is(Player.HeldItem, SerpentFormKind.Gun) || Player.dead)
            {
                GunLoaded = false;
                return;
            }

            // 장전된 동안 총구 주변에 물방울이 돎
            if (Main.netMode != NetmodeID.Server && Main.GameUpdateCount % 3 == 0)
            {
                float a = Main.GameUpdateCount * 0.25f;
                Vector2 off = new Vector2(26f, 0f).RotatedBy(a);
                Dust d = Dust.NewDustPerfect(Player.MountedCenter + off, DustID.BlueTorch, Vector2.Zero, 100, default, 1.2f);
                d.noGravity = true;
            }
        }
    }

    // ===== 공통: 우클릭 중 손에 들고 있는 투사체 =====
    public abstract class SerpentHold : ModProjectile
    {
        protected Player Owner => Main.player[Projectile.owner];
        protected Vector2 Aim => Projectile.velocity.SafeNormalize(Vector2.UnitX * Owner.direction);
        protected ref float Timer => ref Projectile.ai[0];

        protected abstract bool ValidItem(Item item);

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 2;
            Projectile.netImportant = true;
        }

        public override bool ShouldUpdatePosition() => false;

        // 매 틱 호출: 주인이 계속 무기를 들고 있게 하고, 마우스 방향을 따라감. false면 이미 사라짐
        protected bool KeepAlive()
        {
            Player p = Owner;
            if (!p.active || p.dead || p.noItems || p.CCed || !ValidItem(p.HeldItem))
            {
                Projectile.Kill();
                return false;
            }

            Projectile.timeLeft = 2;

            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 aim = (Main.MouseWorld - p.MountedCenter).SafeNormalize(Vector2.UnitX * p.direction);
                if (Vector2.DistanceSquared(aim, Projectile.velocity) > 0.0004f)
                {
                    Projectile.velocity = aim;
                    if (Main.GameUpdateCount % 4 == 0)
                        Projectile.netUpdate = true;
                }
            }

            SetPose(Aim);
            return true;
        }

        protected void SetPose(Vector2 dir)
        {
            Player p = Owner;
            p.ChangeDir(dir.X >= 0f ? 1 : -1);
            p.heldProj = Projectile.whoAmI;
            p.SetDummyItemTime(2);
            p.itemRotation = (float)Math.Atan2(dir.Y * p.direction, dir.X * p.direction);
            Projectile.Center = p.RotatedRelativePoint(p.MountedCenter);
        }

        // 손잡이를 쥐고 angle 방향으로 무기를 그림 (세르펜트 그림은 모두 오른쪽 위를 향한 대각선)
        protected void DrawHeldItem(float angle, Color color, float scale = 1f, Vector2 shift = default)
        {
            Item item = Owner.HeldItem;
            if (item == null || item.IsAir)
                return;
            Main.instance.LoadItem(item.type);
            Texture2D tex = TextureAssets.Item[item.type].Value;

            bool left = Owner.direction < 0;
            float rot = angle + (left ? MathHelper.PiOver4 * 3f : MathHelper.PiOver4);
            Vector2 origin = left ? new Vector2(tex.Width * 0.8f, tex.Height * 0.8f) : new Vector2(tex.Width * 0.2f, tex.Height * 0.8f);
            SpriteEffects fx = left ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            Vector2 pos = Owner.RotatedRelativePoint(Owner.MountedCenter) + shift - Main.screenPosition;
            Main.EntitySpriteDraw(tex, pos, null, color, rot, origin, scale, fx, 0);
        }

        // 발밑의 마법진
        protected static Asset<Texture2D> circleTex;
        protected void DrawChargeCircle(float progress, bool full)
        {
            circleTex ??= ModContent.Request<Texture2D>("fisola/Content/Projectiles/serpent_charge_circle");
            Texture2D tex = circleTex.Value;
            float pulse = full ? 1f + 0.06f * (float)Math.Sin(Main.GameUpdateCount * 0.3f) : 1f;
            float scale = (0.25f + 0.25f * progress) * pulse;
            Vector2 pos = Owner.Bottom + new Vector2(0f, 4f) - Main.screenPosition;
            Color c = Color.White * (0.35f + 0.6f * progress);
            Main.EntitySpriteDraw(tex, pos, null, c, 0f, new Vector2(tex.Width / 2f, tex.Height * 0.72f), scale, SpriteEffects.None, 0);
        }

        protected static void ChargeDust(Vector2 center, float progress)
        {
            if (Main.netMode == NetmodeID.Server || !Main.rand.NextBool(2))
                return;
            Vector2 off = Main.rand.NextVector2CircularEdge(60f, 60f) * (1.1f - progress * 0.5f);
            Dust d = Dust.NewDustPerfect(center + off, DustID.BlueTorch, -off * 0.07f, 100, default, 1.1f + progress * 0.6f);
            d.noGravity = true;
        }
    }

    // ===== 검: 차징 =====
    public class SerpentSwordCharge : SerpentHold
    {
        public override string Texture => "fisola/Content/Projectiles/serpent_charge_circle";
        protected override bool ValidItem(Item item) => SerpentForm.Is(item, SerpentFormKind.Sword);

        float Progress => MathHelper.Clamp(Timer / SerpentAlt.WaveChargeTicks, 0f, 1f);
        bool Full => Timer >= SerpentAlt.WaveChargeTicks;

        public override void AI()
        {
            if (!KeepAlive())
                return;

            Timer++;
            if (Timer == SerpentAlt.WaveChargeTicks)
                SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.6f, Pitch = 0.3f }, Owner.Center);
            if (!Full)
                ChargeDust(Owner.MountedCenter, Progress);
            Lighting.AddLight(Owner.MountedCenter, 0.1f, 0.25f, 0.6f * Progress);

            if (Projectile.owner != Main.myPlayer || Owner.controlUseTile)
                return;

            // 버튼을 놓음
            if (Full)
            {
                Vector2 dir = Aim;
                int dmg = (int)(Projectile.damage * SerpentAlt.WaveDamageRatio);
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), Owner.MountedCenter + dir * 30f, dir * SerpentAlt.WaveSpeed,
                    ModContent.ProjectileType<serpent_tidal_wave>(), dmg, Projectile.knockBack * 2f, Projectile.owner);
                Owner.GetModPlayer<SerpentAltPlayer>().Cooldown = SerpentAlt.WaveCooldown;
                SoundEngine.PlaySound(SoundID.Item71, Owner.Center);
                SoundEngine.PlaySound(SoundID.Splash, Owner.Center);
            }
            Projectile.Kill();
        }

        public override bool PreDraw(ref Color lightColor)
        {
            DrawChargeCircle(Progress, Full);
            // 차징할수록 칼을 뒤로 들어 올림
            float lift = 1.3f * Progress * Owner.direction;
            float angle = Aim.ToRotation() - lift;
            DrawHeldItem(angle, lightColor);
            if (Progress > 0.2f)
            {
                float glow = Full ? 0.55f + 0.25f * (float)Math.Sin(Main.GameUpdateCount * 0.3f) : Progress * 0.45f;
                DrawHeldItem(angle, new Color(120, 180, 255, 0) * glow, 1.08f);
            }
            return false;
        }
    }

    // ===== 검: 거대 물결 검기 =====
    public class serpent_tidal_wave : ModProjectile
    {
        public override string Texture => "fisola/Content/Projectiles/serpent_tidal_wave";

        // 그림(오른쪽으로 볼록한 초승달)에서 중심으로 쓸 위치와 앞쪽 날의 판정
        static readonly Vector2 OriginInTex = new Vector2(230f, 150f);
        const float FrontOffset = 120f;   // 중심에서 앞쪽 날까지
        const float FrontHalfLength = 125f;
        const float FrontThickness = 90f;

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.TrailCacheLength[Type] = 5;
            ProjectileID.Sets.TrailingMode[Type] = 2;
        }

        public override void SetDefaults()
        {
            Projectile.width = 60;
            Projectile.height = 60;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 75;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;   // 적 하나당 한 번만 맞음
            Projectile.scale = SerpentAlt.WaveScale;
        }

        public override void AI()
        {
            Projectile.rotation = Projectile.velocity.ToRotation();
            Projectile.velocity *= 0.985f;
            if (Projectile.timeLeft < 15)
                Projectile.alpha = Math.Min(255, Projectile.alpha + 17);

            Lighting.AddLight(Projectile.Center, 0.2f, 0.45f, 0.9f);
            if (Main.netMode != NetmodeID.Server)
            {
                Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
                Vector2 perp = dir.RotatedBy(MathHelper.PiOver2);
                for (int i = 0; i < 2; i++)
                {
                    Vector2 p = Projectile.Center + dir * FrontOffset * Projectile.scale + perp * Main.rand.NextFloat(-1f, 1f) * FrontHalfLength * Projectile.scale;
                    Dust d = Dust.NewDustPerfect(p, Main.rand.NextBool() ? DustID.BlueTorch : DustID.Water, -dir * 2f, 100, default, 1.3f);
                    d.noGravity = true;
                }
            }
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            Vector2 perp = dir.RotatedBy(MathHelper.PiOver2);
            Vector2 front = Projectile.Center + dir * FrontOffset * Projectile.scale;
            float half = FrontHalfLength * Projectile.scale;
            float point = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                front - perp * half, front + perp * half, FrontThickness * Projectile.scale, ref point);
        }

        // 패시브 [별을 꺼트리는 대양]: 표식이 있는 적에게 검기처럼 추가 피해
        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            if (target.GetGlobalNPC<QuenchMarkNPC>().Timer > 0)
                modifiers.FinalDamage *= 1f + QuenchMarkNPC.DamageBonus;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            bool flip = Projectile.velocity.X < 0f;
            SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 origin = flip ? new Vector2(OriginInTex.X, tex.Height - OriginInTex.Y) : OriginInTex;

            for (int i = Projectile.oldPos.Length - 1; i >= 1; i--)
            {
                if (Projectile.oldPos[i] == Vector2.Zero)
                    continue;
                Vector2 tp = Projectile.oldPos[i] + Projectile.Size / 2f - Main.screenPosition;
                float a = 0.25f * (1f - i / (float)Projectile.oldPos.Length);
                Main.EntitySpriteDraw(tex, tp, null, Color.White * a * Projectile.Opacity, Projectile.oldRot[i], origin, Projectile.scale, fx, 0);
            }
            Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, null, Color.White * Projectile.Opacity,
                Projectile.rotation, origin, Projectile.scale, fx, 0);
            return false;
        }
    }

    // ===== 총: 장전(차징) =====
    public class SerpentGunCharge : SerpentHold
    {
        public override string Texture => "fisola/Content/Projectiles/serpent_charge_circle";
        protected override bool ValidItem(Item item) => SerpentForm.Is(item, SerpentFormKind.Gun);

        float Progress => MathHelper.Clamp(Timer / SerpentAlt.GunChargeTicks, 0f, 1f);

        public override void AI()
        {
            if (!KeepAlive())
                return;

            Timer++;
            ChargeDust(Owner.MountedCenter, Progress);

            if (Projectile.owner != Main.myPlayer)
                return;

            if (Timer >= SerpentAlt.GunChargeTicks)
            {
                Owner.GetModPlayer<SerpentAltPlayer>().GunLoaded = true;
                SoundEngine.PlaySound(SoundID.Item149, Owner.Center);   // 장전 소리
                Projectile.Kill();
            }
            else if (!Owner.controlUseTile)
            {
                Projectile.Kill();   // 다 차기 전에 놓으면 취소
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            DrawChargeCircle(Progress, false);
            DrawHeldItem(Aim.ToRotation(), lightColor);
            DrawHeldItem(Aim.ToRotation(), new Color(120, 180, 255, 0) * (Progress * 0.5f), 1.06f);
            return false;
        }
    }

    // ===== 총: 좌클릭을 누르는 동안 연사 =====
    public class SerpentGunBarrage : SerpentHold
    {
        public override string Texture => "fisola/Content/Projectiles/gun_bullet_big";
        protected override bool ValidItem(Item item) => SerpentForm.Is(item, SerpentFormKind.Gun);

        public override void AI()
        {
            if (!KeepAlive())
                return;

            if (Projectile.owner == Main.myPlayer)
            {
                if (!Owner.controlUseItem || Timer >= SerpentAlt.BarrageTicks)
                {
                    Owner.GetModPlayer<SerpentAltPlayer>().Cooldown = SerpentAlt.BarrageCooldown;
                    Projectile.Kill();
                    return;
                }

                if (Timer % SerpentAlt.BarrageInterval == 0)
                {
                    Vector2 dir = Aim;
                    Vector2 muzzle = Owner.MountedCenter + dir * 40f;
                    Vector2 vel = dir.RotatedByRandom(0.03f) * SerpentAlt.BarrageSpeed;
                    int dmg = (int)(Projectile.damage * SerpentAlt.BarrageRatio(Owner.GetModPlayer<SerpentPlayer>().Level));
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), muzzle, vel,
                        ModContent.ProjectileType<gun_barrage_bullet>(), dmg, Projectile.knockBack, Projectile.owner);
                    SoundEngine.PlaySound(SoundID.Item11 with { Volume = 0.7f, PitchVariance = 0.15f }, Owner.Center);
                }
            }
            Timer++;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            // 발사할 때마다 살짝 뒤로 밀림
            float recoil = (Timer % SerpentAlt.BarrageInterval) < 2 ? -4f : 0f;
            DrawHeldItem(Aim.ToRotation(), lightColor, 1f, Aim * recoil);
            return false;
        }
    }

    // 연사 탄: 곧게 날아가는 큰 탄 (적 하나에 맞으면 사라짐)
    public class gun_barrage_bullet : ModProjectile
    {
        public override string Texture => "fisola/Content/Projectiles/gun_bullet_big";
        const float HeadFracX = 0.72f;
        const float DrawScale = 0.55f;

        public override void SetDefaults()
        {
            Projectile.width = 20;
            Projectile.height = 20;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.DamageType = DamageClass.Ranged;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 80;
            Projectile.extraUpdates = 1;
            Projectile.tileCollide = true;
            Projectile.ignoreWater = true;
        }

        public override void AI()
        {
            Projectile.rotation = Projectile.velocity.ToRotation();
            Lighting.AddLight(Projectile.Center, 0.1f, 0.25f, 0.55f);
            if (Projectile.timeLeft < 10)
                Projectile.alpha = Math.Min(255, Projectile.alpha + 25);
        }

        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            if (Projectile.owner == Main.myPlayer)
                SerpentForm.ApplyProvidence(Main.player[Projectile.owner], ref modifiers);
        }

        public override void OnKill(int timeLeft)
        {
            for (int i = 0; i < 6; i++)
            {
                Dust d = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.BlueTorch, 0f, 0f, 100, default, 1.1f);
                d.noGravity = true;
                d.velocity *= 1.5f;
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Vector2 origin = new Vector2(tex.Width * HeadFracX, tex.Height / 2f);
            SpriteEffects fx = Math.Abs(Projectile.rotation) > MathHelper.PiOver2 ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, null, Color.White * Projectile.Opacity,
                Projectile.rotation, origin, DrawScale, fx, 0);
            return false;
        }
    }

    // ===== 지팡이: 캐스팅 후 레이저 =====
    public class SerpentLaser : SerpentHold
    {
        public override string Texture => "fisola/Content/Projectiles/serpent_laser_1";
        protected override bool ValidItem(Item item) => SerpentForm.Is(item, SerpentFormKind.Staff);

        static Asset<Texture2D>[] laserTex;
        static Asset<Texture2D>[] pillarTex;

        // 레이저 그림에서 앞뒤 별 모양 부분의 폭 (그림 픽셀)
        const int StartCap = 60;
        const int EndCap = 50;
        const float BeamScaleY = 0.65f;
        const float RefHeight = 74f;     // serpent_laser_1 높이 기준
        const float TipDistance = 50f;   // 지팡이 끝까지의 거리

        ref float BeamAngle => ref Projectile.ai[1];
        bool Firing => Timer >= SerpentAlt.LaserCastTicks;
        float beamLength;

        public override void SetDefaults()
        {
            base.SetDefaults();
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Magic;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = SerpentAlt.LaserHitCooldown;
        }

        public override void OnSpawn(IEntitySource source)
        {
            Projectile.damage = (int)(Projectile.damage * SerpentAlt.LaserDamageRatio);
            BeamAngle = Projectile.velocity.ToRotation();
        }

        public override bool? CanDamage() => Firing ? null : false;

        Vector2 BeamDir => BeamAngle.ToRotationVector2();
        Vector2 BeamStart => Owner.RotatedRelativePoint(Owner.MountedCenter) + BeamDir * TipDistance;

        public override void AI()
        {
            if (!KeepAlive())
                return;

            // 레이저는 마우스 쪽으로 천천히 돌아감
            float target = Aim.ToRotation();
            float diff = MathHelper.WrapAngle(target - BeamAngle);
            BeamAngle += MathHelper.Clamp(diff, -SerpentAlt.LaserTurnSpeed, SerpentAlt.LaserTurnSpeed);
            SetPose(BeamDir);

            Timer++;

            if (Projectile.owner == Main.myPlayer)
            {
                if (!Owner.controlUseTile)
                {
                    Projectile.Kill();
                    return;
                }
                if (Firing && (Timer - SerpentAlt.LaserCastTicks) % SerpentAlt.LaserManaInterval == 0)
                {
                    if (!Owner.CheckMana(Owner.HeldItem, SerpentAlt.LaserManaCost, true))
                    {
                        Projectile.Kill();
                        return;
                    }
                }
            }

            if (!Firing)
            {
                ChargeDust(Owner.MountedCenter, Timer / SerpentAlt.LaserCastTicks);
                return;
            }
            if (Timer == SerpentAlt.LaserCastTicks)
                SoundEngine.PlaySound(SoundID.Item122, Owner.Center);
            if (Timer % 20 == 0)
                SoundEngine.PlaySound(SoundID.Item15 with { Volume = 0.4f }, Owner.Center);

            // 벽에 막히는 길이
            float[] samples = new float[3];
            Collision.LaserScan(BeamStart, BeamDir, 16f, SerpentAlt.LaserMaxLength, samples);
            beamLength = (samples[0] + samples[1] + samples[2]) / 3f;

            DelegateMethods.v3_1 = new Vector3(0.2f, 0.45f, 0.9f);
            Utils.PlotTileLine(BeamStart, BeamStart + BeamDir * beamLength, 26f, DelegateMethods.CastLight);

            if (Main.netMode != NetmodeID.Server && Main.rand.NextBool(2))
            {
                Vector2 end = BeamStart + BeamDir * beamLength;
                Dust d = Dust.NewDustPerfect(end, DustID.BlueTorch, Main.rand.NextVector2Circular(3f, 3f), 100, default, 1.4f);
                d.noGravity = true;
            }
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            if (!Firing)
                return false;
            float point = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                BeamStart, BeamStart + BeamDir * beamLength, 30f, ref point);
        }

        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            if (Projectile.owner == Main.myPlayer)
                SerpentForm.ApplyProvidence(Main.player[Projectile.owner], ref modifiers);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            laserTex ??= new[] { ModContent.Request<Texture2D>("fisola/Content/Projectiles/serpent_laser_1"), ModContent.Request<Texture2D>("fisola/Content/Projectiles/serpent_laser_2") };
            pillarTex ??= new[] { ModContent.Request<Texture2D>("fisola/Content/Projectiles/serpent_pillar_1"), ModContent.Request<Texture2D>("fisola/Content/Projectiles/serpent_pillar_2") };

            // 캐스팅: 발밑에서 물기둥이 솟음 (발사 후 서서히 사라짐)
            float pillarFade = Firing ? 1f - MathHelper.Clamp((Timer - SerpentAlt.LaserCastTicks) / 15f, 0f, 1f) : 1f;
            if (pillarFade > 0f)
            {
                Texture2D pt = pillarTex[(int)(Timer / 6) % 2].Value;
                float grow = MathHelper.Clamp(Timer / SerpentAlt.LaserCastTicks, 0f, 1f);
                Vector2 scale = new Vector2(0.55f, 0.6f * grow);
                Main.EntitySpriteDraw(pt, Owner.Bottom + new Vector2(0f, 6f) - Main.screenPosition, null, Color.White * 0.75f * pillarFade,
                    0f, new Vector2(pt.Width / 2f, pt.Height), scale, SpriteEffects.None, 0);
            }

            DrawHeldItem(BeamAngle, lightColor);

            if (!Firing || beamLength <= 0f)
                return false;

            // 레이저: 앞 별 / 늘어나는 몸통 / 끝 별 로 나눠 그림
            Texture2D tex = laserTex[(int)(Timer / 4) % 2].Value;
            float rot = BeamAngle;
            int h = tex.Height;
            float sy = BeamScaleY * (RefHeight / h) * (1f + 0.05f * (float)Math.Sin(Timer * 0.5f));   // 두 프레임의 굵기를 맞춤
            int bodyW = tex.Width - StartCap - EndCap;
            Vector2 start = BeamStart - Main.screenPosition;
            Color c = Color.White;

            float capS = StartCap * sy, capE = EndCap * sy;
            float bodyLen = Math.Max(0f, beamLength - capE);
            Main.EntitySpriteDraw(tex, start, new Rectangle(0, 0, StartCap, h), c, rot, new Vector2(StartCap * 0.5f, h / 2f), sy, SpriteEffects.None, 0);
            if (bodyLen > capS * 0.5f)
            {
                Vector2 bodyPos = start + BeamDir * (capS * 0.5f);
                float sx = (bodyLen - capS * 0.5f) / bodyW;
                Main.EntitySpriteDraw(tex, bodyPos, new Rectangle(StartCap, 0, bodyW, h), c, rot, new Vector2(0f, h / 2f), new Vector2(sx, sy), SpriteEffects.None, 0);
            }
            Main.EntitySpriteDraw(tex, start + BeamDir * bodyLen, new Rectangle(tex.Width - EndCap, 0, EndCap, h), c, rot, new Vector2(0f, h / 2f), sy, SpriteEffects.None, 0);
            return false;
        }
    }

    // ===== 삼지창: 채찍 =====
    public class serpent_whip : ModProjectile
    {
        public override string Texture => "fisola/Content/Projectiles/serpent_whip";   // 채찍 끝 보석
        static Asset<Texture2D> handleTex, segmentTex;

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.IsAWhip[Type] = true;
        }

        public override void SetDefaults()
        {
            Projectile.DefaultToWhip();
            Projectile.WhipSettings.Segments = 20;
            Projectile.WhipSettings.RangeMultiplier = SerpentAlt.WhipLengthMul;
        }

        public override void PostAI()
        {
            if (Main.netMode == NetmodeID.Server || !Main.rand.NextBool(2))
                return;
            List<Vector2> pts = new List<Vector2>();
            Projectile.FillWhipControlPoints(Projectile, pts);
            if (pts.Count == 0)
                return;
            Dust d = Dust.NewDustPerfect(pts[pts.Count - 1], DustID.BlueTorch, Vector2.Zero, 100, default, 1.2f);
            d.noGravity = true;
        }

        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            if (Projectile.owner == Main.myPlayer)
                SerpentForm.ApplyProvidence(Main.player[Projectile.owner], ref modifiers);
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            // 표식과 소환수 표적은 채찍을 친 사람에게만 적용
            if (Projectile.owner == Main.myPlayer)
            {
                QuenchMarkNPC.MarkWhip(target, SerpentAlt.WhipTagTicks);
                Main.player[Projectile.owner].MinionAttackTargetNPC = target.whoAmI;   // 소환수가 이 적을 노림
            }
            Projectile.damage = (int)(Projectile.damage * 0.7f);                    // 여러 적을 맞힐수록 피해 감소 (바닐라 채찍과 같음)
        }

        public override bool PreDraw(ref Color lightColor)
        {
            handleTex ??= ModContent.Request<Texture2D>("fisola/Content/Projectiles/serpent_whip_handle");
            segmentTex ??= ModContent.Request<Texture2D>("fisola/Content/Projectiles/serpent_whip_segment");

            List<Vector2> pts = new List<Vector2>();
            Projectile.FillWhipControlPoints(Projectile, pts);
            if (pts.Count < 2)
                return false;

            Texture2D seg = segmentTex.Value;
            Texture2D handle = handleTex.Value;
            Texture2D tip = TextureAssets.Projectile[Type].Value;

            // 사슬
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 a = pts[i], b = pts[i + 1];
                Vector2 diff = b - a;
                float rot = diff.ToRotation() - MathHelper.PiOver2;
                Color col = Color.Lerp(Lighting.GetColor(a.ToTileCoordinates()), Color.White, 0.5f);
                Vector2 scale = new Vector2(1f, (diff.Length() + 1f) / seg.Height);
                Main.EntitySpriteDraw(seg, a - Main.screenPosition, null, col, rot, new Vector2(seg.Width / 2f, 0f), scale, SpriteEffects.None, 0);
            }

            // 손잡이 (그림 위쪽이 사슬과 이어짐)
            {
                Vector2 dir = pts[1] - pts[0];
                float rot = dir.ToRotation() + MathHelper.PiOver2;
                Color col = Color.Lerp(Lighting.GetColor(pts[0].ToTileCoordinates()), Color.White, 0.5f);
                Main.EntitySpriteDraw(handle, pts[0] - Main.screenPosition, null, col, rot, new Vector2(handle.Width / 2f, handle.Height * 0.15f), 1f, SpriteEffects.None, 0);
            }

            // 끝 보석 (그림 위쪽이 사슬과 이어짐)
            {
                Vector2 end = pts[pts.Count - 1];
                Vector2 dir = end - pts[pts.Count - 2];
                float rot = dir.ToRotation() - MathHelper.PiOver2;
                Main.EntitySpriteDraw(tip, end - Main.screenPosition, null, Color.White, rot, new Vector2(tip.Width / 2f, 2f), 1f, SpriteEffects.None, 0);
            }
            return false;
        }
    }
}
