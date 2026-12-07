using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MusicPillWidget
{
    public class SettingsWindow : Window
    {
        private readonly SettingsStore _store;
        private readonly MainWindow _owner;
        private Slider _widthSlider;
        private Slider _heightSlider;
        private bool _isSyncing;

        public SettingsWindow(SettingsStore store, MainWindow owner)
        {
            _store = store;
            _owner = owner;

            Title = "Music Pill Settings";
            Width = 430;
            Height = 640;
            MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.CanResizeWithGrip;
            Background = new SolidColorBrush(Color.FromRgb(18, 18, 23));
            Foreground = Brushes.White;
            FontFamily = new FontFamily("Segoe UI");
            Owner = owner;

            var root = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(18, 18, 23)),
                Padding = new Thickness(20)
            };
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            var panel = new StackPanel();
            scroll.Content = panel;
            root.Child = scroll;
            Content = root;

            BuildUi(panel);
        }

        private void BuildUi(StackPanel panel)
        {
            AddHeader(panel, "Music Pill");
            AddDescription(panel, "Drag the pill anywhere. Drag its edges or corners to resize. Right-click it for quick actions.");

            _widthSlider = AddSlider(panel, "Width", 200, 1400, _store.Settings.Width, 1,
                value =>
                {
                    _store.Settings.Width = value;
                    if (_store.Settings.Height > value / 1.5)
                    {
                        _heightSlider.Value = Math.Max(64, value / 1.5);
                    }
                    ApplyLive();
                });
            _heightSlider = AddSlider(panel, "Height", 64, 180, _store.Settings.Height, 1,
                value =>
                {
                    _store.Settings.Height = value;
                    if (_store.Settings.Width < value * 1.5)
                    {
                        _widthSlider.Value = Math.Min(1400, value * 1.5);
                    }
                    ApplyLive();
                });

            AddSlider(panel, "Transparency", 0.35, 1.0, _store.Settings.Opacity, 0.05,
                value =>
                {
                    _store.Settings.Opacity = value;
                    ApplyLive();
                });

            AddSlider(panel, "Artwork size", 0.6, 1.2, _store.Settings.ArtworkScale, 0.05,
                value =>
                {
                    _store.Settings.ArtworkScale = value;
                    ApplyLive();
                });
            AddCheck(panel, "Rounded artwork", _store.Settings.ArtworkRounded, value =>
            {
                _store.Settings.ArtworkRounded = value;
                Commit();
            });
            AddSlider(panel, "Artwork roundness", 0.0, 0.5, _store.Settings.ArtworkRoundness, 0.02,
                value =>
                {
                    _store.Settings.ArtworkRoundness = value;
                    ApplyLive();
                });
            AddSlider(panel, "Text/icon offset", -15, 35, _store.Settings.ContentOffsetX, 1,
                value =>
                {
                    _store.Settings.ContentOffsetX = value;
                    ApplyLive();
                });
            AddSlider(panel, "Font scale", 0.8, 1.4, _store.Settings.FontScale, 0.05,
                value =>
                {
                    _store.Settings.FontScale = value;
                    ApplyLive();
                });
            AddSlider(panel, "Pill roundness", 0.0, 1.0, _store.Settings.PillRoundness, 0.02,
                value =>
                {
                    _store.Settings.PillRoundness = value;
                    ApplyLive();
                });

            AddHeader(panel, "Display");
            AddCheck(panel, "Show album artwork", _store.Settings.ShowArtwork, value =>
            {
                _store.Settings.ShowArtwork = value;
                Commit();
            });
            AddCheck(panel, "Blurred artwork background", _store.Settings.BlurredBackground, value =>
            {
                _store.Settings.BlurredBackground = value;
                Commit();
            });
            AddCheck(panel, "Show playback controls", _store.Settings.ShowControls, value =>
            {
                _store.Settings.ShowControls = value;
                Commit();
            });
            AddCheck(panel, "Always on top", _store.Settings.AlwaysOnTop, value =>
            {
                _store.Settings.AlwaysOnTop = value;
                Commit();
            });
            AddCheck(panel, "Lock position and size", _store.Settings.PositionLocked, value =>
            {
                _store.Settings.PositionLocked = value;
                Commit();
            });

            AddHeader(panel, "Startup");
            AddCheck(panel, "Launch with Windows", _store.Settings.LaunchAtStartup, value =>
            {
                _store.SetLaunchAtStartup(value);
            });

            AddHeader(panel, "Layout");
            var reset = MakeButton("Reset position and size");
            reset.Click += (sender, args) =>
            {
                _owner.ResetLayout();
                _isSyncing = true;
                try
                {
                    _widthSlider.Value = _store.Settings.Width;
                    _heightSlider.Value = _store.Settings.Height;
                }
                finally
                {
                    _isSyncing = false;
                }
            };
            panel.Children.Add(reset);

            var close = MakeButton("Close");
            close.HorizontalAlignment = HorizontalAlignment.Stretch;
            close.Margin = new Thickness(0, 18, 0, 0);
            close.Click += (sender, args) => Close();
            panel.Children.Add(close);
        }

        private void ApplyLive()
        {
            if (_isSyncing)
            {
                return;
            }
            _owner.ApplySettings(true, false);
        }

        private void Commit()
        {
            if (_isSyncing)
            {
                return;
            }
            _store.NotifyChanged();
        }

        private void AddHeader(StackPanel panel, string text)
        {
            panel.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = 17,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 18, 0, 8)
            });
        }

        private void AddDescription(StackPanel panel, string text)
        {
            panel.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromArgb(170, 255, 255, 255)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            });
        }

        private Slider AddSlider(StackPanel panel, string label, double min, double max, double value, double tick, Action<double> onChanged)
        {
            var header = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var name = new TextBlock
            {
                Text = label,
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(name, Dock.Left);
            header.Children.Add(name);
            var valueText = new TextBlock
            {
                Text = value.ToString("0.##"),
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromArgb(170, 255, 255, 255)),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            header.Children.Add(valueText);
            panel.Children.Add(header);

            var slider = new Slider
            {
                Minimum = min,
                Maximum = max,
                Value = value,
                TickFrequency = tick,
                IsSnapToTickEnabled = tick >= 1,
                Margin = new Thickness(0, 4, 0, 8)
            };
            slider.ValueChanged += (sender, args) =>
            {
                valueText.Text = slider.Value.ToString("0.##");
                onChanged(slider.Value);
            };
            panel.Children.Add(slider);
            return slider;
        }

        private void AddCheck(StackPanel panel, string label, bool value, Action<bool> onChanged)
        {
            var check = new CheckBox
            {
                Content = label,
                IsChecked = value,
                FontSize = 13,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 7, 0, 0)
            };
            check.Checked += (sender, args) => onChanged(true);
            check.Unchecked += (sender, args) => onChanged(false);
            panel.Children.Add(check);
        }

        private Button MakeButton(string text)
        {
            return new Button
            {
                Content = text,
                HorizontalAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(14, 8, 14, 8),
                Margin = new Thickness(0, 10, 0, 0),
                Background = new SolidColorBrush(Color.FromRgb(42, 42, 51)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(58, 58, 68)),
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };
        }
    }
}
