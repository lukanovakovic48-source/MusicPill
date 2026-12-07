using System;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace MusicPillWidget
{
    public class AppSettings
    {
        public AppSettings()
        {
            Width = 460;
            Height = 96;
            AnchorX = 0;
            AnchorY = 0;
            HasPosition = false;
            SchemaVersion = 3;
            Opacity = 0.88;
            ArtworkScale = 1.0;
            ArtworkRounded = true;
            ArtworkRoundness = 0.16;
            ContentOffsetX = 0.0;
            FontScale = 1.4;
            PillRoundness = 1.0;
            ShowArtwork = true;
            BlurredBackground = true;
            ShowControls = true;
            AlwaysOnTop = false;
            PositionLocked = false;
            LaunchAtStartup = false;
            AccentColor = "#0D0D13";
            BackdropOpacity = 0.3;
            HasSettingsWindowPosition = false;
            SettingsWindowLeft = 0;
            SettingsWindowTop = 0;
            SettingsWindowWidth = 460;
            SettingsWindowHeight = 680;
        }

        public double Width { get; set; }
        public double Height { get; set; }
        public double AnchorX { get; set; }
        public double AnchorY { get; set; }
        public bool HasPosition { get; set; }
        public int SchemaVersion { get; set; }
        public double Opacity { get; set; }
        public double ArtworkScale { get; set; }
        public bool ArtworkRounded { get; set; }
        public double ArtworkRoundness { get; set; }
        public double ContentOffsetX { get; set; }
        public double FontScale { get; set; }
        public double PillRoundness { get; set; }
        public bool ShowArtwork { get; set; }
        public bool BlurredBackground { get; set; }
        public bool ShowControls { get; set; }
        public bool AlwaysOnTop { get; set; }
        public bool PositionLocked { get; set; }
        public bool LaunchAtStartup { get; set; }
        public string AccentColor { get; set; }
        public double BackdropOpacity { get; set; }
        public bool HasSettingsWindowPosition { get; set; }
        public double SettingsWindowLeft { get; set; }
        public double SettingsWindowTop { get; set; }
        public double SettingsWindowWidth { get; set; }
        public double SettingsWindowHeight { get; set; }
    }

    public class SettingsStore
    {
        private static readonly string SettingsDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MusicPillWidget");

        private static readonly string SettingsPath = Path.Combine(SettingsDirectory, "settings.json");
        private readonly JavaScriptSerializer _serializer = new JavaScriptSerializer();

        public AppSettings Settings { get; private set; }
        public event EventHandler Changed;

        private SettingsStore(AppSettings settings)
        {
            Settings = settings;
        }

        public static string DataDirectory
        {
            get { return SettingsDirectory; }
        }

        public static SettingsStore Load()
        {
            AppSettings settings = null;
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var serializer = new JavaScriptSerializer();
                    settings = serializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath));
                }
            }
            catch
            {
                settings = null;
            }

            if (settings == null)
            {
                settings = new AppSettings();
            }

            if (settings.SchemaVersion < 2)
            {
                settings.HasPosition = false;
                settings.SchemaVersion = 2;
            }
            if (settings.SchemaVersion < 3)
            {
                settings.PillRoundness = 1.0;
                settings.SchemaVersion = 3;
            }

            if (settings.ArtworkScale <= 0)
            {
                settings.ArtworkScale = 1.0;
            }
            if (settings.ArtworkRoundness < 0)
            {
                settings.ArtworkRoundness = 0.16;
            }
            if (settings.FontScale <= 0)
            {
                settings.FontScale = 1.4;
            }
            settings.Width = Clamp(settings.Width, 200, 1400, 460);
            settings.Height = Clamp(settings.Height, 64, 180, 96);
            settings.Opacity = Clamp(settings.Opacity, 0.35, 1.0, 0.88);
            settings.ArtworkScale = Clamp(settings.ArtworkScale, 0.6, 1.2, 1.0);
            settings.ArtworkRoundness = Clamp(settings.ArtworkRoundness, 0.0, 0.5, 0.16);
            settings.ContentOffsetX = Clamp(settings.ContentOffsetX, -15, 35, 0.0);
            settings.FontScale = Clamp(settings.FontScale, 0.8, 1.4, 1.4);
            settings.PillRoundness = Clamp(settings.PillRoundness, 0.0, 1.0, 1.0);
            if (string.IsNullOrWhiteSpace(settings.AccentColor))
            {
                settings.AccentColor = "#0D0D13";
            }
            settings.BackdropOpacity = Clamp(settings.BackdropOpacity, 0.05, 0.6, 0.3);
            settings.SettingsWindowWidth = Clamp(settings.SettingsWindowWidth, 380, 900, 460);
            settings.SettingsWindowHeight = Clamp(settings.SettingsWindowHeight, 480, 1400, 680);
            return new SettingsStore(settings);
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(SettingsDirectory);
                string tempPath = SettingsPath + ".tmp";
                File.WriteAllText(tempPath, _serializer.Serialize(Settings));
                if (File.Exists(SettingsPath))
                {
                    File.Replace(tempPath, SettingsPath, null);
                }
                else
                {
                    File.Move(tempPath, SettingsPath);
                }
            }
            catch
            {
            }
        }

        public void NotifyChanged()
        {
            Save();
            EventHandler handler = Changed;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        public void SetLaunchAtStartup(bool enabled)
        {
            Settings.LaunchAtStartup = enabled;
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                {
                    if (key != null && enabled)
                    {
                        key.SetValue("MusicPillWidget", "\"" + GetExecutablePath() + "\"");
                    }
                    else if (key != null)
                    {
                        key.DeleteValue("MusicPillWidget", false);
                    }
                }
            }
            catch
            {
            }

            NotifyChanged();
        }

        public static string GetExecutablePath()
        {
            var assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
            return assembly.Location;
        }

        public static double Clamp(double value, double min, double max, double fallback)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return fallback;
            }
            if (value < min)
            {
                return min;
            }
            if (value > max)
            {
                return max;
            }
            return value;
        }
    }
}
