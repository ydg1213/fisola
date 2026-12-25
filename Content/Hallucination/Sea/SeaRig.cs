using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace fisola.Content.Hallucination.Sea
{
    // ================================================================
    //  정보의 바다 보스(아스모데이우스, 알트린데)의 몸을 조립하는 도구
    //   몸이 여러 장의 그림으로 나뉘어 있고, 관절과 줄을 계산해서 그릴 목록을 만듭니다.
    //   좌표는 화면 픽셀, 그림은 모두 오른쪽을 보는 상태가 0도입니다.
    // ================================================================
    public struct RigPart
    {
        public string Tex;
        public int Frame, Frames;     // 세로로 쌓인 그림에서 몇 번째 칸인지
        public Vector2 Pos, Origin, Scale;
        public float Rot, Alpha;
        public bool FlipX, FlipY;
        public Color Tint;
        public bool Glow;             // 빛처럼 더해서 그림 (주변 밝기 무시)
    }

    // 끝이 자유롭게 흔들리는 줄 (촉수). 보이는 모습에만 쓰임
    public class RigRope
    {
        public readonly Vector2[] P;
        readonly Vector2[] old;
        public readonly float Length;    // 마디 하나의 길이
        bool ready;

        public RigRope(int points, float length)
        {
            P = new Vector2[points];
            old = new Vector2[points];
            Length = length;
        }

        public void Update(Vector2 root, Vector2 rootDir, Vector2 pull, float wave, float time)
        {
            if (!ready || Vector2.Distance(P[0], root) > 900f)
            {
                ready = true;
                for (int i = 0; i < P.Length; i++)
                    P[i] = old[i] = root + rootDir * Length * i;
            }
            Vector2 carry = (root - P[0]) * 0.6f;     // 몸이 움직인 만큼 어느 정도 같이 따라감
            for (int i = 1; i < P.Length; i++)
            {
                Vector2 v = (P[i] - old[i]) * 0.93f;
                P[i] += carry;
                old[i] = P[i];
                float k = i / (float)P.Length;
                P[i] += v + pull + new Vector2((float)Math.Sin(time * 0.05f - i * 0.55f + wave) * 0.32f * (0.3f + k), 0f);
            }
            P[0] = root;
            for (int it = 0; it < 4; it++)
            {
                P[1] = Vector2.Lerp(P[1], root + rootDir * Length, 0.5f);
                for (int i = 1; i < P.Length; i++)
                {
                    Vector2 d = P[i] - P[i - 1];
                    float len = Math.Max(0.01f, d.Length());
                    Vector2 fix = d * ((len - Length) / len);
                    if (i == 1) P[i] -= fix;
                    else { P[i - 1] += fix * 0.5f; P[i] -= fix * 0.5f; }
                }
                for (int i = 2; i < P.Length; i++)      // 날카롭게 꺾이지 않게 펴 줌
                    P[i] = Vector2.Lerp(P[i], P[i - 1] * 2f - P[i - 2], 0.07f);
                P[0] = root;
            }
        }
    }

    public class Rig
    {
        public readonly List<RigPart> Parts = new List<RigPart>();
        public Color Tint = Color.White;

        public void Clear() => Parts.Clear();

        public void Add(string tex, Vector2 pos, Vector2 origin, float rot, float scaleX = 1f, float scaleY = 1f,
            bool flipX = false, bool flipY = false, int frame = 0, int frames = 1, float alpha = 1f, bool glow = false, Color? tint = null) =>
            Parts.Add(new RigPart
            {
                Tex = tex, Pos = pos, Origin = origin, Rot = rot, Scale = new Vector2(scaleX, scaleY),
                FlipX = flipX, FlipY = flipY, Frame = frame, Frames = frames, Alpha = alpha, Glow = glow, Tint = tint ?? Tint
            });

        // 두 마디 팔: 어깨에서 목표까지 닿도록 팔꿈치 자리를 구함
        public static Vector2 Elbow(Vector2 shoulder, ref Vector2 hand, float a, float b, float bend)
        {
            Vector2 d = hand - shoulder;
            float len = d.Length();
            if (len < 1f) { d = new Vector2(0f, 1f); len = 1f; }
            float reach = MathHelper.Clamp(len, Math.Abs(a - b) + 6f, a + b - 3f);
            d /= len;
            hand = shoulder + d * reach;
            float cos = MathHelper.Clamp((a * a + reach * reach - b * b) / (2f * a * reach), -1f, 1f);
            float ang = Angle(d) + (float)Math.Acos(cos) * bend;
            return shoulder + new Vector2((float)Math.Cos(ang), (float)Math.Sin(ang)) * a;
        }

        public static float Angle(Vector2 v) => (float)Math.Atan2(v.Y, v.X);
        public static Vector2 Dir(float a) => new Vector2((float)Math.Cos(a), (float)Math.Sin(a));

        public static Vector2 Turn(Vector2 v, float a)
        {
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            return new Vector2(v.X * c - v.Y * s, v.X * s + v.Y * c);
        }
    }

    // ================================================================
    //  아스모데이우스의 몸: 왕관 가시 고리, 뿔 달린 갓, 가면과 갈비뼈, 네 팔, 촉수
    // ================================================================
    public class AsmodeiusRig : Rig
    {
        // 갓(해파리 우산)의 중심은 심장에서 이만큼 위
        public const float BellUp = 130f;
        const float UpperLen = 74f, ForeLen = 88f;

        public Vector2 Bell;               // 갓의 중심
        public float BellRot;
        public readonly Vector2[] Hand = new Vector2[4];      // 손이 있는 자리 (0·1 왼쪽 위아래, 2·3 오른쪽 위아래)
        public readonly bool[] Hook = new bool[4];
        readonly RigRope[] thin = new RigRope[12];
        readonly RigRope[] thick = new RigRope[5];
        bool ready;
        float haloRot;

        public AsmodeiusRig()
        {
            for (int i = 0; i < thin.Length; i++)
                thin[i] = new RigRope(i % 3 == 1 ? 13 : 10, 32f);
            for (int i = 0; i < thick.Length; i++)
                thick[i] = new RigRope(i == 2 ? 9 : i % 4 == 0 ? 7 : 8, 34f);
        }

        // heart 심장 자리, vel 속도, hands 손이 가려는 곳(심장 기준), pulse 갓이 오므라드는 정도(0~1)
        public void Update(Vector2 heart, Vector2 vel, Vector2[] hands, float time, float haloSpeed)
        {
            Vector2 want = heart + new Vector2(-vel.X * 2.2f, -BellUp + (float)Math.Sin(time * 0.05f) * 5f);
            if (!ready || Vector2.Distance(Bell, want) > 500f)
            {
                Bell = want;
                for (int i = 0; i < 4; i++)
                    Hand[i] = heart + hands[i];
            }
            ready = true;
            Bell += vel;
            Bell = Vector2.Lerp(Bell, want, 0.2f);
            BellRot = MathHelper.Lerp(BellRot, MathHelper.Clamp(vel.X * 0.018f, -0.3f, 0.3f), 0.1f);
            haloRot += haloSpeed;
            for (int i = 0; i < 4; i++)
                Hand[i] = Vector2.Lerp(Hand[i] + vel, heart + hands[i], 0.13f);
            for (int i = 0; i < thin.Length; i++)
            {
                float u = (i + 0.5f) / thin.Length * 2f - 1f;
                Vector2 root = Bell + Turn(new Vector2(u * 148f, 14f + 22f * (float)Math.Sqrt(1f - u * u) * (InFront(i) ? -0.4f : 0.8f)), BellRot);
                thin[i].Update(root, Dir(MathHelper.PiOver2 - u * 0.35f), new Vector2(u * 0.05f, 0.34f), i * 1.7f, time);
            }
            for (int i = 0; i < thick.Length; i++)
            {
                float u = i / 2f - 1f;
                thick[i].Update(heart + new Vector2(u * 34f, 74f - Math.Abs(u) * 8f), Dir(MathHelper.PiOver2 - u * 0.6f), new Vector2(u * 0.10f, 0.3f), i * 1.3f + 2f, time);
            }
        }

        void Rope(RigRope r, bool frill, float taper, int seed, float shade)
        {
            Color c = new Color(shade, shade, shade);
            int n = r.P.Length - 1;
            for (int i = n - 1; i >= 0; i--)
            {
                Vector2 d = r.P[i + 1] - r.P[i];
                float k = 1f - taper * i / n;
                bool tip = i == n - 1;
                int frame = tip ? 4 : frill ? i % 2 : (i + seed) % 3 == 0 ? 3 : 2;
                Add("Asmo_Links", r.P[i], new Vector2(3f, 24f), Angle(d), (d.Length() + 5f) / 40f, tip && frill ? 1.2f : k, frame: frame, frames: 5, tint: c);
            }
        }

        // eyes: 갓의 눈이 뜬 정도 (0 감음, 1 실눈, 2 뜸, 3 금이 간 채 모두 뜸), look 눈동자가 보는 쪽
        public void Build(Vector2 heart, float lean, int eyes, bool broken, float pulse, float heartGlow, float haloAlpha)
        {
            Clear();
            Vector2 crown = Bell + Turn(new Vector2(0f, -84f), BellRot);
            Add("Asmo_Halo", crown, new Vector2(200f, 200f), haloRot, 1f, 1f, alpha: haloAlpha);

            for (int i = 0; i < thin.Length; i++)
                if (!InFront(i))
                    Rope(thin[i], false, 0.45f, i, 0.62f);
            float sx = 1f - pulse * 0.10f, sy = 1f + pulse * 0.10f;
            Add("Asmo_Under", Bell, new Vector2(184f, 44f), BellRot, sx, sy);
            for (int i = 0; i < thick.Length; i++)
                Rope(thick[i == 4 ? 2 : i < 2 ? i : i + 1], true, 0.5f, i, 0.88f);   // 가운데 것을 맨 앞에
            Arm(1, heart, true);
            Arm(3, heart, true);
            Add("Asmo_Body", heart, new Vector2(96f, 138f), lean, frame: broken ? 1 : 0, frames: 2);
            if (heartGlow > 0f)
                Add("Asmo_Body", heart, new Vector2(96f, 138f), lean, frame: broken ? 1 : 0, frames: 2, alpha: heartGlow * 0.35f, glow: true, tint: new Color(255, 150, 90));
            Arm(0, heart, false);
            Arm(2, heart, false);
            Add("Asmo_Bell", Bell, new Vector2(184f, 232f), BellRot, sx, sy, frame: eyes, frames: 4);
            for (int i = 0; i < thin.Length; i++)
                if (InFront(i))
                    Rope(thin[i], false, 0.45f, i, 1f);
        }

        // 갓의 앞쪽에 매달린 촉수 (얼굴을 가리지 않게 양옆 것만)
        static bool InFront(int i) => i == 1 || i == 3 || i == 8 || i == 10;

        void Arm(int i, Vector2 heart, bool back)
        {
            float side = i < 2 ? -1f : 1f;
            Vector2 shoulder = heart + (back ? new Vector2(side * 30f, -14f) : new Vector2(side * 54f, -38f));
            Vector2 hand = Hand[i];
            Vector2 elbow = Elbow(shoulder, ref hand, UpperLen, ForeLen, side * (back ? -1f : 1f));
            float a = Angle(elbow - shoulder), b = Angle(hand - elbow);
            bool flip = side < 0f;
            Color c = back ? new Color(0.72f, 0.72f, 0.78f) : Color.White;
            Add("Asmo_Upper", shoulder, new Vector2(11f, 18f), a, flipY: flip, tint: c);
            Add("Asmo_Hand", hand, new Vector2(8f, 44f), b + side * (Hook[i] ? 0.35f : 0.1f), flipY: flip, frame: Hook[i] ? 1 : 0, frames: 2, tint: c);
            Add("Asmo_Fore", elbow, new Vector2(12f, 20f), b, flipY: flip, tint: c);
        }

        // 갓에 달린 눈들의 자리 (탄이 나오는 곳)
        public static readonly Vector2[] EyeAt = { new Vector2(-58f, -74f), new Vector2(58f, -74f), new Vector2(-122f, -40f), new Vector2(122f, -40f), new Vector2(0f, -112f) };
        public Vector2 Eye(int i) => Bell + Turn(EyeAt[i], BellRot);
    }

    // ================================================================
    //  알트린데의 몸: 톱주둥이 머리와 턱, 불꽃 갈기, 용광로 가슴, 칼날 날개, 두 팔과 큰 톱검, 꼬리
    // ================================================================
    public class AltlindeRig : Rig
    {
        const float UpperLen = 84f, ForeLen = 100f;
        public const int Blades = 6;            // 한쪽 날개의 칼날 수
        const int TailCount = 9;
        const float TailLen = 46f;

        readonly Vector2[] tail = new Vector2[TailCount + 1];
        bool ready;
        public Vector2 SwordHand, ClawHand;     // 실제 손 자리
        public float SwordRot;                  // 검이 향한 각도
        public Vector2 HeadPos;
        public float HeadRot;

        // face 보는 쪽(1 오른쪽, -1 왼쪽), sword·claw 손이 가려는 곳(가슴 기준), swordRot 검의 각도
        public void Update(Vector2 chest, Vector2 vel, int face, float lean, Vector2 sword, Vector2 claw, float swordRot, float headRot, float time, float stiff = 0.2f)
        {
            Vector2 hip = chest + Turn(new Vector2(0f, 98f), lean);
            if (!ready || Vector2.Distance(tail[0], hip) > 700f)
            {
                for (int i = 0; i <= TailCount; i++)
                    tail[i] = hip + new Vector2(-face * i * 12f, i * TailLen * 0.8f);
                SwordHand = chest + sword;
                ClawHand = chest + claw;
                SwordRot = swordRot;
                HeadRot = headRot;
            }
            ready = true;
            tail[0] = hip;
            for (int i = 1; i <= TailCount; i++)
            {
                float k = i / (float)TailCount;
                // 아래로 처지다가 끝이 뒤로 말려 올라감. 빠르게 움직이면 뒤로 끌림
                float rest = MathHelper.PiOver2 + lean * 0.8f + face * (0.10f + k * 1.55f) + (float)Math.Sin(time * 0.055f - i * 0.6f) * 0.20f;
                Vector2 dir = Dir(rest) * 0.35f + (tail[i] - tail[i - 1]) / TailLen;
                if (dir.LengthSquared() < 0.01f) dir = Dir(rest);
                dir.Normalize();
                tail[i] = tail[i - 1] + dir * TailLen;
            }
            SwordHand = Vector2.Lerp(SwordHand + vel, chest + sword, stiff);
            ClawHand = Vector2.Lerp(ClawHand + vel, chest + claw, 0.14f);
            SwordHand = InReach(chest, lean, face, SwordHand);
            ClawHand = InReach(chest, lean, -face, ClawHand);
            SwordRot += MathHelper.WrapAngle(swordRot - SwordRot) * stiff;
            HeadRot += MathHelper.WrapAngle(headRot - HeadRot) * 0.12f;
        }

        static Vector2 Shoulder(Vector2 chest, float lean, int side) => chest + Turn(new Vector2(side * 84f, -48f), lean);

        static Vector2 InReach(Vector2 chest, float lean, int side, Vector2 hand)
        {
            Vector2 s = Shoulder(chest, lean, side), d = hand - s;
            float len = d.Length();
            return len > UpperLen + ForeLen - 4f ? s + d * ((UpperLen + ForeLen - 4f) / len) : hand;
        }

        // 검의 손잡이 쪽 끝과 칼끝 (검에 닿았는지 볼 때 사용)
        public Vector2 BladeStart => SwordHand + Dir(SwordRot) * 70f;
        public Vector2 BladeEnd => SwordHand + Dir(SwordRot) * 372f;

        // jaw 입이 벌어진 정도(0~1), wing 날개가 펼쳐진 정도(0~1), rage 가슴이 열린 상태, teeth 톱니의 움직임(0·1)
        public void Build(Vector2 chest, int face, float lean, float jaw, float wing, bool rage, int teeth, float time, float heat, bool holdSword, int missingBlades = 0)
        {
            Clear();
            bool l = face < 0;
            // 날개: 뒤쪽 칼날부터
            for (int side = -1; side <= 1; side += 2)
                for (int i = Blades - 1; i >= 0; i--)
                {
                    if (i + (side > 0 ? Blades : 0) < missingBlades)
                        continue;
                    float k = i / (float)(Blades - 1);
                    float flap = (float)Math.Sin(time * 0.06f - i * 0.35f) * 0.07f;
                    float up = MathHelper.Lerp(1.25f - k * 0.42f, 1.18f - k * 1.62f, wing) + flap;     // 0이면 옆, 양수면 위
                    float rot = side > 0 ? -up : MathHelper.Pi + up;
                    Vector2 root = chest + Turn(new Vector2(side * (30f + k * 8f), -52f + k * 30f), lean);
                    float len = 1.12f + 0.16f * (float)Math.Sin(k * Math.PI);
                    Add("Alt_Blade", root, new Vector2(8f, 32f), rot + lean, len, 1.1f, flipY: side < 0, tint: new Color(0.86f, 0.84f, 0.9f));
                }

            // 꼬리: 끝에서부터 겹쳐 그림
            Vector2 end = tail[TailCount] - tail[TailCount - 1];
            Add("Alt_Fin", tail[TailCount] - end * 0.35f, new Vector2(14f, 72f), Angle(end), 1f, 1f, flipY: !l);
            for (int i = TailCount - 1; i >= 0; i--)
            {
                Vector2 d = tail[i + 1] - tail[i];
                Add("Alt_Tail", tail[i], new Vector2(14f, 48f), Angle(d), 0.98f, 1.02f - 0.52f * i / TailCount, flipY: !l);
            }

            // 뒤쪽 팔 (발톱)
            Arm(chest, lean, -face, ClawHand, face, false);

            // 갈기와 머리
            Vector2 neck = chest + Turn(new Vector2(face * 2f, -72f), lean);
            float hr = l ? MathHelper.Pi + HeadRot : HeadRot;    // 그림은 오른쪽을 보므로, 왼쪽이면 위아래를 뒤집어 돌림
            HeadPos = neck;
            Vector2 At(float x, float y) => neck + Turn(new Vector2(x - 38f, (y - 172f) * face), hr * 1f + (l ? MathHelper.Pi : 0f) * 0f);
            for (int i = 8; i >= 0; i--)
            {
                float k = i / 8f;
                Vector2 root = At(44f + (1f - k) * 44f, 40f + k * 62f);
                float a = hr + face * (MathHelper.Pi + 0.55f - k * 1.0f + (float)Math.Sin(time * 0.12f - i * 0.8f) * 0.14f);
                if (l) a = hr + MathHelper.Pi - (0.55f - k * 1.0f + (float)Math.Sin(time * 0.12f - i * 0.8f) * 0.14f);
                Add("Alt_Lock", root, new Vector2(8f, 22f), a, 1.0f + 0.16f * (float)Math.Sin(i * 2.1f) + heat * 0.15f, 1f + heat * 0.15f, flipY: l == (i % 2 == 0));
            }
            Add("Alt_Head", neck, new Vector2(38f, 172f), hr, flipY: l, frame: rage ? 1 : 0, frames: 2);
            Add("Alt_Jaw", At(84f, 110f), new Vector2(34f, 36f), hr + face * (0.02f + jaw * 0.5f), 0.86f, 0.95f, flipY: l);

            Add("Alt_Torso", chest, new Vector2(128f, 116f), lean, frame: rage ? 1 : 0, frames: 2);
            if (heat > 0f)
                Add("Alt_Torso", chest, new Vector2(128f, 116f), lean, frame: rage ? 1 : 0, frames: 2, alpha: heat * 0.4f, glow: true, tint: new Color(255, 120, 60));

            // 앞쪽 팔과 검
            Arm(chest, lean, face, SwordHand, face, holdSword, teeth);
        }

        void Arm(Vector2 chest, float lean, int side, Vector2 want, int face, bool sword, int teeth = 0)
        {
            Vector2 shoulder = Shoulder(chest, lean, side);
            Vector2 hand = want;
            Vector2 elbow = Elbow(shoulder, ref hand, UpperLen, ForeLen, side * -1f);
            float a = Angle(elbow - shoulder), b = Angle(hand - elbow);
            bool flip = side < 0;
            Add("Alt_Upper", shoulder, new Vector2(14f, 30f), a, flipY: flip);
            if (sword)
            {
                Vector2 grip = hand + Dir(b) * 22f;
                Add("Alt_Sword", grip, new Vector2(34f, 60f), SwordRot, flipY: flip, frame: teeth, frames: 2);
            }
            Add("Alt_Hand", hand, new Vector2(8f, 44f), sword ? SwordRot + (Math.Cos(b - SwordRot) < 0 ? MathHelper.Pi : 0f) : b, flipY: flip, frame: sword ? 1 : 0, frames: 2);
            Add("Alt_Fore", elbow, new Vector2(16f, 48f), b, flipY: flip);
        }
    }
}
