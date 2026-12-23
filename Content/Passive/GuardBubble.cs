using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Quest;
using fisola.Content.Projectiles;

namespace fisola.Content.Passive
{
    // 패시브 [수호의 물거품]: 피격 1회(대미지와 그 공격의 상태이상)를 막고, 깨지면 일정 시간 뒤 다시 생성
    public class GuardBubblePlayer : ModPlayer
    {
        // ===== 조정하기 쉬운 숫자들 =====
        public const int RegenTicks = 1200;  // 재생성 시간 (60 = 1초, 1200 = 20초)

        public bool ShieldUp;
        int regenTimer;
        bool wasUnlocked;

        bool Unlocked => Player.GetModPlayer<QuestPlayer>().IsDone(QuestLine.SeaSerpent);

        public override void PostUpdate()
        {
            if (Player.whoAmI != Main.myPlayer)
                return;

            if (!Unlocked)
            {
                ShieldUp = false;
                wasUnlocked = false;
                return;
            }

            // 해금된 직후(또는 접속 직후)에는 보호막이 바로 생성됨
            if (!wasUnlocked)
            {
                wasUnlocked = true;
                ShieldUp = true;
                regenTimer = 0;
                mascot.Play(Player, mascot.ActionDefense);
            }

            if (Player.dead)
                return;

            if (!ShieldUp)
            {
                regenTimer++;
                if (regenTimer >= RegenTicks)
                {
                    ShieldUp = true;
                    regenTimer = 0;
                    SoundEngine.PlaySound(SoundID.MaxMana, Player.Center);
                    mascot.Play(Player, mascot.ActionDefense);
                }
            }

            // 보호막이 켜져 있는 동안 이펙트(발사체)를 유지
            if (ShieldUp)
            {
                int type = ModContent.ProjectileType<GuardBubbleProj>();
                if (Player.ownedProjectileCounts[type] < 1)
                    Projectile.NewProjectile(Player.GetSource_Misc("GuardBubble"), Player.Center, Vector2.Zero, type, 0, 0f, Player.whoAmI);
            }
        }

        // 막을 수 있는 공격(적의 접촉, 발사체 등)이 닿으면 대미지와 상태이상 없이 보호막만 깨짐
        public override bool ConsumableDodge(Player.HurtInfo info)
        {
            if (!ShieldUp)
                return false;

            ShieldUp = false;
            regenTimer = 0;
            Player.SetImmuneTimeForAllTypes(Player.longInvince ? 100 : 60);

            SoundEngine.PlaySound(SoundID.Shatter, Player.Center);
            for (int i = 0; i < 24; i++)
            {
                Dust d = Dust.NewDustDirect(Player.Center - new Vector2(30f), 60, 60, DustID.BlueTorch, 0f, 0f, 100, default, 1.4f);
                d.velocity = Main.rand.NextVector2Circular(4f, 4f);
                d.noGravity = true;
            }

            return true;
        }
    }

    // 보호막 이미지를 플레이어 주변에 그리는 이펙트 전용 발사체
    public class GuardBubbleProj : ModProjectile
    {
        public override string Texture => "fisola/Content/Passive/guardbubble";

        // ===== 조정하기 쉬운 숫자들 =====
        const float Diameter = 100f;  // 보호막의 화면상 지름 (픽셀)
        const int PopTicks = 14;      // 깨질 때 퍼지며 사라지는 시간

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.aiStyle = -1;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.timeLeft = 5;
            Projectile.netImportant = true;   // 나중에 접속한 사람에게도 보이게
        }

        public override void AI()
        {
            Player owner = Main.player[Projectile.owner];
            if (!owner.active)
            {
                Projectile.Kill();
                return;
            }

            Projectile.Center = owner.Center;

            if (Projectile.ai[0] == 0f)
            {
                Projectile.timeLeft = 5; // 보호막이 켜져 있는 동안 유지

                // 내 캐릭터의 보호막이 꺼지면(깨짐, 사망) 사라지는 연출로 전환하고 다른 화면에도 알림
                if (Projectile.owner == Main.myPlayer && (owner.dead || !owner.GetModPlayer<GuardBubblePlayer>().ShieldUp))
                {
                    Projectile.ai[0] = 1f;
                    Projectile.netUpdate = true;
                }
            }
            else if (Projectile.localAI[0] == 0f)
            {
                Projectile.localAI[0] = 1f;
                Projectile.timeLeft = PopTicks;
            }

            Lighting.AddLight(Projectile.Center, 0.1f, 0.3f, 0.6f);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            float scale = Diameter / tex.Width;
            float alpha = 0.9f;

            if (Projectile.ai[0] == 0f)
            {
                // 살짝 숨 쉬듯 커졌다 작아짐
                scale *= 1f + 0.03f * (float)Math.Sin(Main.GameUpdateCount * 0.1f);
            }
            else
            {
                // 깨질 때: 커지면서 투명해짐
                float p = 1f - Projectile.timeLeft / (float)PopTicks;
                scale *= 1f + 0.4f * p;
                alpha *= 1f - p;
            }

            Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, null, Color.White * alpha,
                0f, new Vector2(tex.Width / 2f, tex.Height / 2f), scale, SpriteEffects.None, 0);

            return false;
        }
    }
}