using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using fisola.Content.Dialogue;

namespace fisola.Content.Hallucination.Sea
{
    // ================================================================
    //  긴급 연락: 할루 앞으로 이동한 뒤, 보라 보호막을 톱검으로 내리치는 알트린데
    //   보호막과 알트린데는 이 플레이어의 화면에만 보이는 연출입니다. (멀티에서도 퀘스트는 각자 진행)
    //   대화가 끝나면 보호막이 깨지고, 알트린데가 있던 바로 그 자리에 진짜 보스가 나타남
    // ================================================================
    public class SeaSiege : ModSystem
    {
        // ===== 조정하기 쉬운 숫자들 =====
        const float Radius = 350f;            // 보호막 반지름 (동공 방을 감싸는 크기)
        const int TalkAt = 175;               // 이동하고 나서 대화가 시작될 때까지 (60 = 1초)
        const int Beat = 78, Impact = 50;     // 검을 한 번 휘두르는 주기와, 그 안에서 보호막에 닿는 때
        const float PlayerSide = 170f;        // 할루에게서 플레이어까지 (픽셀). 오른쪽에 세워야 알트린데가 화면에 다 들어옴
        const float LeaveRange = 2600f;       // 이만큼 멀어지면 취소되고, 피솔라에게 다시 말을 걸어야 함
        const int MaxCracks = 7;

        public static bool Active { get; private set; }

        static int time, count;
        static bool talked;
        static float shield, body, flash;     // 보호막 / 알트린데 / 맞은 순간의 빛 (0~1)
        static float lean, sword, heat;
        static AltlindeRig rig;
        static readonly List<(float angle, float turn)> cracks = new List<(float, float)>();

        // 동공 방의 가운데
        static Vector2 Center => HalluWorld.HaluHome - new Vector2(0f, 24f);
        static readonly Vector2 Post = new Vector2(660f, -190f);        // 보호막 밖, 알트린데가 서 있는 곳
        static Vector2 Chest => Center + Post + new Vector2(0f, (float)Math.Sin(Main.GameUpdateCount * 0.05f) * 8f);

        public override void OnWorldLoad() => Reset();
        public override void OnWorldUnload() => Reset();

        static void Reset()
        {
            Active = talked = false;
            shield = body = flash = 0f;
            time = count = 0;
            cracks.Clear();
        }

        // 피솔라의 대화가 끝났을 때: 할루 앞으로 이동
        public static void Rush(Player p)
        {
            if (!HalluWorld.Generated)
                return;
            Reset();
            Vector2 to = HalluWorld.HaluHome + new Vector2(PlayerSide - p.width / 2f, -p.height - 2f);
            if (Collision.SolidCollision(to, p.width, p.height))
                to = HalluWorld.HaluHome + new Vector2(-p.width / 2f, -p.height - 2f);
            p.RemoveAllGrapplingHooks();
            p.Teleport(to, 1);
            p.velocity = Vector2.Zero;
            p.ChangeDir(1);
            if (Main.netMode == NetmodeID.MultiplayerClient)
                NetMessage.SendData(MessageID.TeleportEntity, -1, -1, null, 0, p.whoAmI, to.X, to.Y, 1);
            sword = -2.4f;
            rig = new AltlindeRig();
            Active = true;
        }

        // 할루의 말이 끝났을 때: 보호막이 깨지고 보스전 시작
        public static void Break(Player p)
        {
            Active = false;
            flash = 1f;
            Shatter();
            SeaQuest.Fight(p, true, Chest - new Vector2(0f, 16f));
        }

        public override void PostUpdateEverything()
        {
            if (Main.dedServ)
                return;
            flash *= 0.9f;
            if (!Active)
            {
                shield = Math.Max(0f, shield - 0.06f);
                body = Math.Max(0f, body - 0.03f);     // 진짜 보스가 같은 자리에서 나타나는 동안 겹쳐서 사라짐
                if (body > 0f)
                    Pose(-2.4f, 0.1f);
                return;
            }

            Player p = Main.LocalPlayer;
            if (!p.active || p.dead || !HalluWorld.Generated || Vector2.Distance(p.Center, Center) > LeaveRange || SeaBoss.AnyAlive())
            {
                Active = false;
                return;
            }

            time++;
            shield = Math.Min(1f, shield + 0.04f);
            body = Math.Min(1f, body + 0.025f);
            Swing();

            if (time >= TalkAt && !talked && !DialogueManager.Active)
            {
                DialogueManager.Start(SeaQuest.Met(p, true) ? SeaQuest.SiegeAgainId : SeaQuest.SiegeId);
                talked = DialogueManager.Active;
            }
        }

        // ---- 검을 뒤로 젖혔다가 보호막을 내리침 ----
        static void Swing()
        {
            int c = time % Beat;
            float toShield = (Center - Chest).ToRotation();          // 거의 왼쪽
            float high = toShield + 2.0f, low = toShield + 0.4f;       // 위로 젖힌 각도 / 칼날이 보호막 위쪽에 걸리는 각도
            float k = c < 34 ? 0f : c < Impact ? (float)Math.Pow((c - 34f) / (Impact - 34f), 3) : 1f;
            float back = c < Impact + 8 ? 1f : MathHelper.SmoothStep(1f, 0f, (c - Impact - 8f) / (Beat - Impact - 8f));
            Pose(MathHelper.Lerp(high, low, k * back), c >= 34 && c < Impact + 6 ? 0.8f : 0.2f);
            if (c == 34)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.4f, Volume = 0.8f }, Chest);
            if (c == Impact)
                Hit();
        }

        static void Pose(float swordRot, float stiff)
        {
            if (rig == null)
                return;
            float t = Main.GameUpdateCount;
            sword = MathHelper.Lerp(sword, swordRot, stiff);
            lean = MathHelper.Lerp(lean, Active ? -0.22f : 0f, 0.1f);
            heat = 0.35f + 0.25f * (float)Math.Sin(t * 0.1f) + flash * 0.4f;
            Vector2 hand = AltlindeRig.Dir(sword) * 95f + new Vector2(-84f, -20f);
            rig.Update(Chest, Vector2.Zero, -1, lean, hand, new Vector2(150f, -10f), sword, -0.15f, t, stiff);
            Lighting.AddLight(Chest, 1.2f * body, 0.55f * body, 0.25f * body);
        }

        // 칼날이 보호막 표면과 만나는 곳
        static Vector2 Touch()
        {
            for (float k = 0f; k < 1f; k += 0.04f)
            {
                Vector2 at = Vector2.Lerp(rig.BladeStart, rig.BladeEnd, k);
                if (Vector2.Distance(at, Center) <= Radius)
                    return at;
            }
            return rig.BladeEnd;
        }

        static void Hit()
        {
            float angle = (Touch() - Center).ToRotation() + Main.rand.NextFloat(-0.12f, 0.12f);
            Vector2 dir = angle.ToRotationVector2(), at = Center + dir * Radius;
            count++;
            flash = 1f;
            cracks.Add((angle, Main.rand.NextFloat(MathHelper.TwoPi)));
            if (cracks.Count > MaxCracks)
                cracks.RemoveAt(0);

            SoundEngine.PlaySound(SoundID.Item62 with { Pitch = 0.2f, Volume = 0.7f }, at);
            SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.5f, Volume = 1.1f }, at);
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(at, -dir, DialogueManager.Active ? 4f : 9f, 6f, 20, -1f, "fisola: Siege"));
            for (int i = 0; i < 34; i++)
            {
                Vector2 v = dir.RotatedBy(Main.rand.NextFloat(-1.2f, 1.2f)) * Main.rand.NextFloat(3f, 13f);
                Dust d = Dust.NewDustPerfect(at, i % 2 == 0 ? DustID.Torch : DustID.PurpleTorch, v, 0, default, 2.1f);
                d.noGravity = true;
            }
        }

        static void Shatter()
        {
            SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.7f, Volume = 1.5f }, Center);
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.2f }, Center);
            for (int i = 0; i < 150; i++)
            {
                Vector2 dir = Main.rand.NextVector2CircularEdge(1f, 1f);
                Dust d = Dust.NewDustPerfect(Center + dir * Radius * Main.rand.NextFloat(0.9f, 1f), DustID.PurpleTorch,
                    dir * Main.rand.NextFloat(1f, 9f), 0, default, Main.rand.NextFloat(1.4f, 2.6f));
                d.noGravity = true;
            }
        }

        // ---- 그리기 (블럭 위, 캐릭터 뒤) ----
        public override void PostDrawTiles()
        {
            if (Main.dedServ || shield <= 0f && body <= 0f || !HalluWorld.Generated)
                return;
            SpriteBatch sb = Main.spriteBatch;
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
            if (body > 0f && rig != null)
            {
                rig.Build(Chest, -1, lean, 0.7f, 0.9f, false, (int)(Main.GameUpdateCount / 3 % 2), Main.GameUpdateCount, heat, true);
                SeaBoss.DrawRig(sb, rig, Main.screenPosition, Color.White, body);
            }
            DrawShield(sb, Center - Main.screenPosition);
            sb.End();
        }

        static void DrawShield(SpriteBatch sb, Vector2 at)
        {
            if (shield <= 0f)
                return;
            Texture2D dome = SeaBoss.Tex("SiegeShield"), crack = SeaBoss.Tex("SiegeCrack");
            float grow = Active ? 0.94f + 0.06f * MathHelper.SmoothStep(0f, 1f, shield) : 1f + (1f - shield) * 0.25f;   // 깨질 때는 퍼지며 사라짐
            float scale = Radius * 2f / dome.Width * grow;
            float pulse = 0.85f + 0.1f * (float)Math.Sin(Main.GlobalTimeWrappedHourly * 3f);
            Color c = Color.Lerp(new Color(205, 150, 255), Color.White, flash * 0.7f);
            c.A = 90;
            sb.Draw(dome, at, null, c * (shield * (pulse + flash * 0.5f)), 0f, dome.Size() / 2f, scale, SpriteEffects.None, 0f);
            for (int i = 0; i < cracks.Count; i++)
            {
                var (angle, turn) = cracks[i];
                float fresh = i == cracks.Count - 1 ? 0.75f + flash * 0.25f : 0.55f;
                sb.Draw(crack, at + angle.ToRotationVector2() * (Radius - 34f) * grow, null, new Color(235, 215, 255, 60) * (shield * fresh),
                    turn, crack.Size() / 2f, 1.5f, SpriteEffects.None, 0f);
            }
        }
    }
}
