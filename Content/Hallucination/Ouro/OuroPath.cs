using System;
using Microsoft.Xna.Framework;

namespace fisola.Content.Hallucination.Ouro
{
    // ================================================================
    //  우로보로스의 몸이 지나가는 '닫힌 길'
    //   머리와 꼬리가 항상 붙어 있도록, 모든 마디를 끝이 없는 한 바퀴 위에 같은 간격으로 놓습니다.
    //   모양마다 한 바퀴의 길이를 1로 맞춰 두어서, 어떤 모양이 되어도 마디 간격이 같습니다.
    // ================================================================
    public static class OuroPath
    {
        public const int Circle = 0, Infinity = 1, Flower = 2;
        const int Samples = 512;
        static readonly Vector2[][] table = { Build(CirclePoint), Build(InfinityPoint), Build(FlowerPoint) };

        static Vector2 CirclePoint(double t) => new Vector2((float)Math.Cos(t), (float)Math.Sin(t));

        // 옆으로 누운 8 (∞)
        static Vector2 InfinityPoint(double t)
        {
            double d = 1 + Math.Sin(t) * Math.Sin(t);
            return new Vector2((float)(Math.Cos(t) / d), (float)(1.25 * Math.Sin(t) * Math.Cos(t) / d));
        }

        // 다섯 번 굽이치는 고리
        static Vector2 FlowerPoint(double t)
        {
            double r = 1 + 0.2 * Math.Cos(5 * t);
            return new Vector2((float)(r * Math.Cos(t)), (float)(r * Math.Sin(t)));
        }

        // 길이를 재서 같은 간격의 점으로 바꿈 (한 바퀴 길이 = 1)
        static Vector2[] Build(Func<double, Vector2> f)
        {
            const int Fine = 8192;
            var pts = new Vector2[Fine + 1];
            var len = new double[Fine + 1];
            for (int i = 0; i <= Fine; i++)
            {
                pts[i] = f(Math.PI * 2 * i / Fine);
                if (i > 0)
                    len[i] = len[i - 1] + Vector2.Distance(pts[i], pts[i - 1]);
            }
            double total = len[Fine];
            var result = new Vector2[Samples + 1];
            int k = 0;
            for (int i = 0; i <= Samples; i++)
            {
                double want = total * i / Samples;
                while (k < Fine - 1 && len[k + 1] < want)
                    k++;
                double span = len[k + 1] - len[k];
                float f01 = span <= 0 ? 0f : (float)((want - len[k]) / span);
                result[i] = Vector2.Lerp(pts[k], pts[k + 1], MathHelper.Clamp(f01, 0f, 1f)) / (float)total;
            }
            return result;
        }

        // u: 한 바퀴에서의 자리 (0~1, 넘으면 다시 처음부터)
        public static Vector2 At(int shape, float u)
        {
            u -= (float)Math.Floor(u);
            float x = u * Samples;
            int i = Math.Min((int)x, Samples - 1);
            return Vector2.Lerp(table[shape][i], table[shape][i + 1], x - i);
        }
    }
}
