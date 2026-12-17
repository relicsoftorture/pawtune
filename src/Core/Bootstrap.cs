using System;

namespace PawTune.Core
{
    // Percentile bootstrap for the difference of two medians. Uses its own generator (xorshift64*) so
    // the same seed gives the same interval on Mono and on Windows.
    public static class Bootstrap
    {
        public const int MinResamples = 200;

        public static void MedianDiffCi(double[] a, double[] b, int resamples, int seed, out double diff, out double lo, out double hi)
        {
            if (a == null || b == null || a.Length == 0 || b.Length == 0) throw new ArgumentException("both samples need at least one value");
            if (resamples < MinResamples) throw new ArgumentOutOfRangeException("resamples", "at least " + MinResamples + " resamples are needed");
            diff = Median(b) - Median(a);
            ulong state = 0x9E3779B97F4A7C15UL ^ (ulong)(uint)seed;
            if (state == 0) state = 1;
            double[] diffs = new double[resamples];
            double[] ra = new double[a.Length], rb = new double[b.Length];
            for (int i = 0; i < resamples; i++)
            {
                Draw(a, ra, ref state);
                Draw(b, rb, ref state);
                diffs[i] = Median(rb) - Median(ra);
            }
            Array.Sort(diffs);
            lo = diffs[(int)Math.Floor(0.025 * (resamples - 1))];
            hi = diffs[(int)Math.Ceiling(0.975 * (resamples - 1))];
        }

        static void Draw(double[] from, double[] into, ref ulong state)
        {
            for (int i = 0; i < into.Length; i++)
            {
                state ^= state >> 12;
                state ^= state << 25;
                state ^= state >> 27;
                ulong r = state * 0x2545F4914F6CDD1DUL;
                into[i] = from[(int)(r % (ulong)from.Length)];
            }
        }

        public static double Median(double[] v)
        {
            double[] s = (double[])v.Clone();
            Array.Sort(s);
            int m = s.Length / 2;
            return (s.Length % 2 == 1) ? s[m] : (s[m - 1] + s[m]) / 2.0;
        }
    }
}
