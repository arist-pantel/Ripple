using System;

namespace Ripple
{
    // Bounded FFT; samples never leave memory. Only frequency bands and levels are published.
    internal sealed class AudioFrame
    {
        internal readonly double[] Bands;
        internal readonly double Bass, Level, Beat;
        internal AudioFrame(double[] bands, double bass, double level, double beat) { Bands = bands; Bass = bass; Level = level; Beat = beat; }
        internal static readonly AudioFrame Silent = new AudioFrame(new double[12], 0, 0, 0);
        internal static AudioFrame Demo(double phase)
        {
            var bands = new double[12];
            for (int i = 0; i < bands.Length; i++) bands[i] = .15 + .7 * Math.Abs(Math.Sin(phase * 2 + i * .63)) / (1 + i * .07);
            double beat = Math.Pow(.5 + .5 * Math.Sin(phase * 3), 4);
            return new AudioFrame(bands, .25 + .65 * beat, .45, beat);
        }
    }
    internal sealed class AudioAnalyzer
    {
        private const int Size = 2048;
        private readonly double[] real = new double[Size], imaginary = new double[Size], window = new double[Size], samples = new double[Size];
        private readonly double[] smooth = new double[12];
        private int written, cursor;
        private double bass, level;
        private readonly BeatFollower beatFollower = new BeatFollower();
        internal AudioAnalyzer()
        {
            for (int i = 0; i < Size; i++) window[i] = .5 - .5 * Math.Cos(2 * Math.PI * i / (Size - 1));
        }
        internal void Add(double value)
        {
            samples[cursor] = Double.IsNaN(value) || Double.IsInfinity(value) ? 0 : Math.Max(-1, Math.Min(1, value));
            cursor = (cursor + 1) % Size;
            if (written < Size) written++;
        }
        internal AudioFrame Analyze(int sampleRate)
        {
            if (written < Size || sampleRate < 8000) return AudioFrame.Silent;
            double sum = 0;
            for (int i = 0; i < Size; i++)
            {
                double x = samples[(cursor + i) % Size]; sum += x * x;
                real[i] = x * window[i]; imaginary[i] = 0;
            }
            for (int i = 1, j = 0; i < Size; i++)
            {
                int bit = Size >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { double v = real[i]; real[i] = real[j]; real[j] = v; }
            }
            for (int length = 2; length <= Size; length <<= 1)
            {
                double angle = -2 * Math.PI / length, wr = Math.Cos(angle), wi = Math.Sin(angle);
                for (int start = 0; start < Size; start += length)
                {
                    double ur = 1, ui = 0;
                    for (int i = 0; i < length / 2; i++)
                    {
                        int a = start + i, b = a + length / 2;
                        double r = real[b] * ur - imaginary[b] * ui, m = real[b] * ui + imaginary[b] * ur;
                        real[b] = real[a] - r; imaginary[b] = imaginary[a] - m;
                        real[a] += r; imaginary[a] += m;
                        double next = ur * wr - ui * wi; ui = ur * wi + ui * wr; ur = next;
                    }
                }
            }
            var bands = new double[12]; double bassPeak = 0;
            for (int i = 1; i < Size / 2; i++)
            {
                double f = i * (double)sampleRate / Size;
                if (f < 35 || f >= 16000) continue;
                double amplitude = 4 * Math.Sqrt(real[i] * real[i] + imaginary[i] * imaginary[i]) / Size;
                if (f <= 180) bassPeak = Math.Max(bassPeak, amplitude);
                int band = Math.Min(11, (int)(12 * Math.Log(f / 35) / Math.Log(16000.0 / 35)));
                bands[band] = Math.Max(bands[band], amplitude);
            }
            for (int i = 0; i < bands.Length; i++)
                bands[i] = smooth[i] = Smooth(smooth[i], Math.Min(1, Math.Sqrt(bands[i]) * 1.65));
            bass = Smooth(bass, Math.Min(1, Math.Sqrt(bassPeak) * 1.5));
            double rms = Math.Sqrt(sum / Size);
            level = Smooth(level, Math.Min(1, rms * 2));
            return new AudioFrame(bands, bass, level, beatFollower.Update(bassPeak, rms));
        }
        private static double Smooth(double before, double after) { return before + (after - before) * (after > before ? .65 : .25); }
    }

    // Low-frequency onset envelope: compare the fast energy with a moving baseline.
    // Adaptive normalization helps quieter tracks; release keeps hits visible at 25/12.5 fps.
    internal sealed class BeatFollower
    {
        private double fast, baseline, peak, pulse;

        internal double Update(double bassMagnitude, double rms)
        {
            double energy = rms >= .0008 && bassMagnitude >= .0005
                ? Math.Sqrt(Math.Min(1, bassMagnitude)) : 0;
            double rise = Math.Max(0, energy - fast);
            fast += (energy - fast) * (energy > fast ? .85 : .40);
            peak = Math.Max(fast, peak * .975);
            double reference = Math.Max(.025, Math.Max(peak * .30, baseline));
            double contrast = Math.Min(1, Math.Max(0, (fast - baseline) / reference));
            double onset = Math.Min(1, rise / Math.Max(.035, peak * .45));
            baseline += (fast - baseline) * (fast > baseline ? .13 : .10);
            double relative = Math.Min(1, fast / Math.Max(.035, peak));
            double target = energy > 0 ? .18 * relative + .82 * Math.Max(contrast, onset) : 0;
            pulse = Math.Max(target, pulse * .68);
            if (pulse < .012) pulse = 0;
            return pulse;
        }
    }
}
