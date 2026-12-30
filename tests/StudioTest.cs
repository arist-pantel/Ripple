using System;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

namespace Ripple
{
    internal static class StudioTest
    {
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
        private static void TestBeatResponse(double amplitude)
        {
            var analyzer = new AudioAnalyzer();
            // Short isolated synthetic bass bursts, not a sampled music recording.
            Func<double, AudioFrame> frame = value =>
            {
                for (int i = 0; i < 2048; i++) analyzer.Add(value * Math.Sin(2 * Math.PI * 94 * i / 48000));
                return analyzer.Analyze(48000);
            };
            for (int i = 0; i < 6; i++) frame(0);
            double hit = frame(amplitude).Beat;
            Require(hit > .8, "Clearly detect both quiet and loud bass hits");
            for (int i = 0; i < 40; i++) frame(amplitude);
            double steady = frame(amplitude).Beat;
            Require(steady < hit * .45, "Steady bass must not look like continuous beats");
            for (int i = 0; i < 10; i++) frame(0);
            Require(frame(0).Beat < .05, "Beat decays after silence");
            Require(frame(amplitude).Beat > .7, "Detect the next beat after the first");
            Console.WriteLine("Beat response ({0:F3} amplitude): onset {1:F2}, steady {2:F2}", amplitude, hit, steady);
        }

        internal static void Run()
        {
            var settings = new StudioSettings();
            Require(settings.Visual.Name == "Original" && !settings.Visual.Reactive, "Defaults must preserve the old widget");
            Require(settings.Transition.Effects.Count == 0, "Default transitions must preserve old behaviour");
            var copy = settings.Copy();
            copy.Visual.Effects[0].Count = 18;
            Require(settings.Visual.Effects[0].Count == 5, "Draft changes must not modify active settings");
            copy.Visual = StudioSettings.Presets(false).First(t => t.Name == "Spectrum");
            copy.Visual.Effects.Add(new Effect { Kind = "Particles", Count = -100, Strength = Double.NaN, Speed = 900 });
            copy.Visual.Effects.Add(new Effect { Kind = "Unknown" });
            copy.Transition = StudioSettings.Presets(true).First(t => t.Name == "Ripple");
            copy.Normalize();
            Require(copy.Visual.Effects.Count == 3 && copy.Visual.Effects[2].Count == 1, "Effect validation");
            Require(copy.Visual.Effects[2].Strength == .55 && copy.Visual.Effects[2].Speed == 2, "Bound invalid numeric inputs");
            copy.VisualTemplates.Add(copy.Visual.Copy());
            string directory = Path.Combine(Path.GetTempPath(), "RippleTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string path = Path.Combine(directory, "studio.xml");
                copy.SaveTo(path); copy.LowPower = true; copy.SaveTo(path);
                using (var stream = File.OpenRead(path))
                {
                    var restored = (StudioSettings)new XmlSerializer(typeof(StudioSettings)).Deserialize(stream);
                    restored.Normalize();
                    Require(restored.LowPower && restored.Visual.Reactive && restored.VisualTemplates.Count == 1, "Settings persistence");
                    Require(restored.Transition.Effects.Any(e => e.Kind == "Ripple sweep"), "Transition persistence");
                }
            }
            finally { Directory.Delete(directory, true); }
            Require(StudioSettings.Ease(0, "Ease in out") == 0 && StudioSettings.Ease(1, "Ease out") == 1, "Easing endpoints");
            double combinedFlash = 0;
            for (int i = 0; i < 24; i++) combinedFlash = StudioSettings.CombineFlash(combinedFlash, .15);
            Require(combinedFlash == .10, "Combined flash cap across both racks");
            Require(StudioSettings.CombineFlash(.05, Double.NaN) == .05, "Invalid flash is ignored");
            var bass = new AudioAnalyzer(); var treble = new AudioAnalyzer(); var silence = new AudioAnalyzer();
            for (int i = 0; i < 2048; i++)
            {
                bass.Add(.6 * Math.Sin(2 * Math.PI * 94 * i / 48000));
                treble.Add(.6 * Math.Sin(2 * Math.PI * 6000 * i / 48000)); silence.Add(0);
            }
            AudioFrame low = bass.Analyze(48000), high = treble.Analyze(48000), empty = silence.Analyze(48000);
            Require(low.Bass > .3 && high.Bass < .1, "Bass analyser must distinguish frequencies");
            Require(Array.IndexOf(low.Bands, low.Bands.Max()) < 4 && Array.IndexOf(high.Bands, high.Bands.Max()) >= 8, "Spectrum band location");
            Require(empty.Level == 0 && empty.Bass == 0 && empty.Beat == 0 && empty.Bands.All(b => b == 0), "Silence must remain still");
            Require(low.Beat > .8 && high.Beat < .1, "Low-frequency onsets drive the beat, not high tones");
            TestBeatResponse(.008);
            TestBeatResponse(.55);
            Console.WriteLine("Studio settings, templates, validation and FFT tests passed.");
        }
    }
}
