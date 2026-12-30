using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

namespace Ripple
{
    // Bounded values protect the renderer and make saved templates portable.
    public sealed class Effect
    {
        public string Kind { get; set; }
        public bool Enabled { get; set; }
        public int Count { get; set; }
        public double Strength { get; set; }
        public double Speed { get; set; }
        public double Opacity { get; set; }
        public double Thickness { get; set; }
        public Effect() { Enabled = true; Count = 5; Strength = .55; Speed = 1; Opacity = .65; Thickness = 2; }
        public Effect Copy() { return (Effect)MemberwiseClone(); }
        internal static Effect Of(string kind) { return new Effect { Kind = kind }; }
        internal void Normalize()
        {
            Count = Math.Max(1, Math.Min(24, Count));
            Strength = StudioSettings.Clamp(Strength, 0, 1, .55);
            Speed = StudioSettings.Clamp(Speed, .25, 2, 1);
            Opacity = StudioSettings.Clamp(Opacity, 0, 1, .65);
            Thickness = StudioSettings.Clamp(Thickness, .5, 6, 2);
        }
    }

    public sealed class AnimationTemplate
    {
        public string Name { get; set; }
        public bool Reactive { get; set; }
        public double Duration { get; set; }
        public string Easing { get; set; }
        public List<Effect> Effects { get; set; }
        public AnimationTemplate() { Name = "Custom"; Duration = .8; Easing = "Ease in out"; Effects = new List<Effect>(); }
        public AnimationTemplate Copy()
        {
            return new AnimationTemplate { Name = Name, Reactive = Reactive, Duration = Duration, Easing = Easing,
                Effects = Effects.Select(e => e.Copy()).ToList() };
        }
        internal void Normalize(bool transitions)
        {
            Name = String.IsNullOrWhiteSpace(Name) ? "Custom" : Name.Trim();
            if (Name.Length > 40) Name = Name.Substring(0, 40);
            Duration = StudioSettings.Clamp(Duration, .15, 3, .8);
            if (!new[] { "Linear", "Ease in out", "Ease out" }.Contains(Easing)) Easing = "Ease in out";
            var allowed = transitions ? StudioSettings.TransitionKinds : StudioSettings.VisualKinds;
            Effects = (Effects ?? new List<Effect>()).Where(e => e != null && allowed.Contains(e.Kind)).Take(12).ToList();
            foreach (var e in Effects) e.Normalize();
            if (transitions) Reactive = false;
        }
    }

    public sealed class StudioSettings
    {
        internal static readonly string[] VisualKinds = { "Original ribbon", "Wave lines", "Spectrum", "Soft glow", "Beat pulse", "Particles", "Soft flash" };
        internal static readonly string[] TransitionKinds = { "Artwork crossfade", "Artwork slide", "Dissolve", "Ripple sweep", "Accent morph", "Soft glow", "Particles", "Soft flash" };
        private static readonly string SettingsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ripple", "studio.xml");
        public AnimationTemplate Visual { get; set; }
        public AnimationTemplate Transition { get; set; }
        public List<AnimationTemplate> VisualTemplates { get; set; }
        public List<AnimationTemplate> TransitionTemplates { get; set; }
        public bool LowPower { get; set; }
        public StudioSettings()
        {
            Visual = Presets(false)[0]; Transition = Presets(true)[0];
            VisualTemplates = new List<AnimationTemplate>(); TransitionTemplates = new List<AnimationTemplate>();
        }
        internal StudioSettings Copy()
        {
            return new StudioSettings { Visual = Visual.Copy(), Transition = Transition.Copy(),
                VisualTemplates = VisualTemplates.Select(t => t.Copy()).ToList(),
                TransitionTemplates = TransitionTemplates.Select(t => t.Copy()).ToList(), LowPower = LowPower };
        }
        internal static double Clamp(double x, double min, double max, double fallback)
        {
            return Double.IsNaN(x) || Double.IsInfinity(x) ? fallback : Math.Max(min, Math.Min(max, x));
        }
        internal static AnimationTemplate[] Presets(bool transitions)
        {
            if (transitions) return new[] {
                Make("Original", false), Make("Crossfade", false, "Artwork crossfade", "Accent morph"),
                Make("Slide", false, "Artwork slide", "Accent morph"),
                Make("Ripple", false, "Artwork crossfade", "Ripple sweep", "Accent morph"),
                Make("Dissolve", false, "Dissolve", "Accent morph") };
            return new[] {
                Make("Original", false, "Original ribbon"), Make("Wave", false, "Wave lines", "Soft glow"),
                Make("Spectrum", true, "Spectrum", "Soft glow"), Make("Pulse", true, "Wave lines", "Beat pulse"),
                Make("Minimal", false), Make("Particles", false, "Wave lines", "Particles") };
        }
        private static AnimationTemplate Make(string name, bool reactive, params string[] effects)
        {
            return new AnimationTemplate { Name = name, Reactive = reactive, Effects = effects.Select(Effect.Of).ToList() };
        }
        internal void Normalize()
        {
            Visual = Visual ?? Presets(false)[0]; Transition = Transition ?? Presets(true)[0];
            Visual.Normalize(false); Transition.Normalize(true);
            VisualTemplates = NormalizeList(VisualTemplates, false); TransitionTemplates = NormalizeList(TransitionTemplates, true);
        }
        private static List<AnimationTemplate> NormalizeList(List<AnimationTemplate> templates, bool transitions)
        {
            var result = (templates ?? new List<AnimationTemplate>()).Where(t => t != null).Take(40).ToList();
            foreach (var t in result) t.Normalize(transitions);
            return result;
        }
        internal static StudioSettings Load()
        {
            try
            {
                if (!File.Exists(SettingsPath) || new FileInfo(SettingsPath).Length > 262144) return new StudioSettings();
                using (var stream = File.OpenRead(SettingsPath))
                using (var reader = System.Xml.XmlReader.Create(stream, new System.Xml.XmlReaderSettings {
                    DtdProcessing = System.Xml.DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 262144 }))
                {
                    var value = (StudioSettings)new XmlSerializer(typeof(StudioSettings)).Deserialize(reader);
                    value.Normalize();
                    return value;
                }
            }
            catch (Exception error) { System.Diagnostics.Debug.WriteLine(error); return new StudioSettings(); }
        }
        internal void Save() { SaveTo(SettingsPath); }
        internal void SaveTo(string path)
        {
            Normalize(); Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = File.Create(temp)) new XmlSerializer(typeof(StudioSettings)).Serialize(stream, this);
                if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        // Both tabs share a single bounded flash overlay, even with repeated layers.
        internal static double CombineFlash(double current, double next)
        {
            return Math.Max(Clamp(current, 0, .10, 0), Clamp(next, 0, .10, 0));
        }
        internal static double Ease(double t, string mode)
        {
            t = Clamp(t, 0, 1, 1);
            return mode == "Linear" ? t : mode == "Ease out" ? 1 - (1 - t) * (1 - t) : t * t * (3 - 2 * t);
        }
    }
}
