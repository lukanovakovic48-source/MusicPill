using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MusicPillWidget
{
    public class SettingsWindow : Window
    {
        private static readonly Color CardBackground = Color.FromRgb(24, 24, 31);
        private static readonly Color CaptionForeground = Color.FromArgb(140, 255, 255, 255);
        private static readonly Color SizeAccent = Color.FromRgb(88, 166, 255);
        private static readonly Color AppearanceAccent = Color.FromRgb(188, 140, 255);
        private static readonly Color DisplayAccent = Color.FromRgb(63, 185, 80);
        private static readonly Color StartupAccent = Color.FromRgb(240, 136, 62);

        private static readonly (string Name, string Hex)[] AccentPresets =
        {
            ("Midnight", "#0D0D13"),
            ("Graphite", "#1E1E24"),
            ("Ocean", "#102A43"),
            ("Forest", "#122E24"),
            ("Wine", "#3A1420"),
            ("Iris", "#261A3D"),
            ("Ember", "#33200F"),
            ("Slate", "#14262E")
        };

        private readonly SettingsStore _store;
        private readonly MainWindow _owner;
        private Slider _widthSlider;
        private Slider _heightSlider;
        private WrapPanel _swatchPanel;
        private readonly List<Border> _swatches = new List<Border>();
        private readonly Dictionary<string, Style> _sliderStyles = new Dictionary<string, Style>();
        private Color _sectionAccent = SizeAccent;
        private bool _isSyncing;

        private const string SliderStyleXaml = @"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type Slider}'>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='{x:Type Slider}'>
        <Grid VerticalAlignment='Center'>
          <Border Height='6' CornerRadius='3' Background='#33FFFFFF' VerticalAlignment='Center'/>
          <Track x:Name='PART_Track' VerticalAlignment='Center'>
            <Track.DecreaseRepeatButton>
              <RepeatButton Command='Slider.DecreaseLarge' Focusable='False' IsTabStop='False'>
                <RepeatButton.Template>
                  <ControlTemplate TargetType='{x:Type RepeatButton}'>
                    <Border Height='6' CornerRadius='3' Background='@ACCENT@' VerticalAlignment='Center' Margin='0,0,7,0'/>
                  </ControlTemplate>
                </RepeatButton.Template>
              </RepeatButton>
            </Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton>
              <RepeatButton Command='Slider.IncreaseLarge' Focusable='False' IsTabStop='False'>
                <RepeatButton.Template>
                  <ControlTemplate TargetType='{x:Type RepeatButton}'>
                    <Border Background='Transparent'/>
                  </ControlTemplate>
                </RepeatButton.Template>
              </RepeatButton>
            </Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb>
                <Thumb.Template>
                  <ControlTemplate TargetType='{x:Type Thumb}'>
                    <Ellipse Width='15' Height='15' Fill='@ACCENT@' Stroke='White' StrokeThickness='1.5'/>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";

        public SettingsWindow(SettingsStore store, MainWindow owner)
        {
            _store = store;
            _owner = owner;

            Title = "Music Pill Settings";
            Width = _store.Settings.SettingsWindowWidth;
            Height = _store.Settings.SettingsWindowHeight;
            MinWidth = 400;
            MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.CanResizeWithGrip;
            Background = new SolidColorBrush(Color.FromRgb(15, 15, 20));
            Foreground = Brushes.White;
            FontFamily = new FontFamily("Segoe UI");
            Owner = owner;

            if (_store.Settings.HasSettingsWindowPosition)
            {
                double left = _store.Settings.SettingsWindowLeft;
                double top = _store.Settings.SettingsWindowTop;
                double right = left + Width;
                double bottom = top + Height;
                var bounds = new Rect(
                    SystemParameters.VirtualScreenLeft,
                    SystemParameters.VirtualScreenTop,
                    SystemParameters.VirtualScreenWidth,
                    SystemParameters.VirtualScreenHeight);
                if (right > bounds.Left + 80 && left < bounds.Right - 80 && bottom > bounds.Top && top < bounds.Bottom - 40)
                {
                    Left = left;
                    Top = top;
                    WindowStartupLocation = WindowStartupLocation.Manual;
                }
            }

            var root = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(15, 15, 20)),
                Padding = new Thickness(18)
            };
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            var panel = new StackPanel();
            scroll.Content = panel;
            root.Child = scroll;
            Content = root;

            BuildUi(panel);
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (WindowState == WindowState.Normal)
            {
                _store.Settings.HasSettingsWindowPosition = true;
                _store.Settings.SettingsWindowLeft = Left;
                _store.Settings.SettingsWindowTop = Top;
                _store.Settings.SettingsWindowWidth = Width;
                _store.Settings.SettingsWindowHeight = Height;
                _store.Save();
            }
            base.OnClosing(e);
        }

        private void BuildUi(StackPanel panel)
        {
            AddHeader(panel, "1f3b5", "Music Pill", "Floating track widget for your desktop");

            var sizeCard = AddSection(panel, "1f4cf", "Size", SizeAccent);
            _widthSlider = AddSlider(sizeCard, "2194", "Width", "How wide the pill is", 200, 1400, _store.Settings.Width, 1,
                value =>
                {
                    _store.Settings.Width = value;
                    if (_store.Settings.Height > value / 1.5)
                    {
                        _heightSlider.Value = Math.Max(64, value / 1.5);
                    }
                    ApplyLive();
                });
            _heightSlider = AddSlider(sizeCard, "2195", "Height", "How tall the pill is", 64, 180, _store.Settings.Height, 1,
                value =>
                {
                    _store.Settings.Height = value;
                    if (_store.Settings.Width < value * 1.5)
                    {
                        _widthSlider.Value = Math.Min(1400, value * 1.5);
                    }
                    ApplyLive();
                });

            var appearanceCard = AddSection(panel, "1f3a8", "Appearance", AppearanceAccent);
            AddSlider(appearanceCard, "1f533", "Transparency", "Opacity of the whole pill", 0.35, 1.0, _store.Settings.Opacity, 0.05,
                value =>
                {
                    _store.Settings.Opacity = value;
                    ApplyLive();
                }, "P0");
            AddSwatches(appearanceCard, "1f3a8", "Pill color", "Background tint of the pill");
            AddSlider(appearanceCard, "1f4d0", "Artwork size", "Album art thumbnail scale", 0.6, 1.2, _store.Settings.ArtworkScale, 0.05,
                value =>
                {
                    _store.Settings.ArtworkScale = value;
                    ApplyLive();
                });
            AddCheck(appearanceCard, "1f518", "Rounded artwork", "Round the corners of the album art", _store.Settings.ArtworkRounded, value =>
            {
                _store.Settings.ArtworkRounded = value;
                Commit();
            });
            AddSlider(appearanceCard, "1f7e3", "Artwork roundness", "How rounded the art corners are", 0.0, 0.5, _store.Settings.ArtworkRoundness, 0.02,
                value =>
                {
                    _store.Settings.ArtworkRoundness = value;
                    ApplyLive();
                });
            AddCheck(appearanceCard, "1f32b", "Blurred artwork background", "Fill the pill with a blurred copy of the cover art", _store.Settings.BlurredBackground, value =>
            {
                _store.Settings.BlurredBackground = value;
                Commit();
            });
            AddSlider(appearanceCard, "1f39a", "Backdrop intensity", "Strength of the blurred background", 0.05, 0.6, _store.Settings.BackdropOpacity, 0.05,
                value =>
                {
                    _store.Settings.BackdropOpacity = value;
                    ApplyLive();
                }, "P0");
            AddCheck(appearanceCard, "1f5bc", "Show album artwork", "Show the cover art thumbnail", _store.Settings.ShowArtwork, value =>
            {
                _store.Settings.ShowArtwork = value;
                Commit();
            });
            AddSlider(appearanceCard, "1f3af", "Text/icon offset", "Nudge text and art horizontally", -15, 35, _store.Settings.ContentOffsetX, 1,
                value =>
                {
                    _store.Settings.ContentOffsetX = value;
                    ApplyLive();
                });
            AddSlider(appearanceCard, "1f520", "Font scale", "Size of track text", 0.8, 1.4, _store.Settings.FontScale, 0.05,
                value =>
                {
                    _store.Settings.FontScale = value;
                    ApplyLive();
                });
            AddSlider(appearanceCard, "1f48a", "Pill roundness", "Roundness of the pill itself", 0.0, 1.0, _store.Settings.PillRoundness, 0.02,
                value =>
                {
                    _store.Settings.PillRoundness = value;
                    ApplyLive();
                });

            var displayCard = AddSection(panel, "1f5a5", "Display", DisplayAccent);
            AddCheck(displayCard, "1f39b", "Show playback controls", "Prev / play / next buttons on hover", _store.Settings.ShowControls, value =>
            {
                _store.Settings.ShowControls = value;
                Commit();
            });
            AddCheck(displayCard, "1f4cc", "Always on top", "Keep the pill above other windows", _store.Settings.AlwaysOnTop, value =>
            {
                _store.Settings.AlwaysOnTop = value;
                Commit();
            });
            AddCheck(displayCard, "1f512", "Lock position and size", "Prevent dragging and resizing", _store.Settings.PositionLocked, value =>
            {
                _store.Settings.PositionLocked = value;
                Commit();
            });

            var startupCard = AddSection(panel, "1f680", "Startup", StartupAccent);
            AddCheck(startupCard, "1fa9f", "Launch with Windows", "Start Music Pill at sign-in", _store.Settings.LaunchAtStartup, value =>
            {
                _store.SetLaunchAtStartup(value);
            });

            var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var reset = MakeButton("Reset position and size", false, "1f504");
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
            var close = MakeButton("Done", true, "2705");
            close.Margin = new Thickness(8, 0, 0, 0);
            close.Click += (sender, args) => Close();
            footer.Children.Add(reset);
            footer.Children.Add(close);
            panel.Children.Add(footer);

            SelectSwatch(_store.Settings.AccentColor);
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

        private static Image EmojiIcon(string code, double size = 15)
        {
            return new Image
            {
                Source = new BitmapImage(new Uri("pack://application:,,,/Assets/Emoji/" + code + ".png", UriKind.Absolute)),
                Width = size + 4,
                Height = size + 4,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 7, 0),
                Stretch = Stretch.Uniform
            };
        }

        private static UIElement IconLabel(string icon, string text, double fontSize = 13)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            panel.Children.Add(EmojiIcon(icon));
            panel.Children.Add(new TextBlock { Text = text, FontSize = fontSize, VerticalAlignment = VerticalAlignment.Center });
            return panel;
        }

        private void AddHeader(StackPanel panel, string icon, string title, string subtitle)
        {
            var banner = new Border
            {
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16, 14, 16, 14),
                Margin = new Thickness(0, 0, 0, 14),
                Background = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(1, 1),
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromRgb(67, 56, 202), 0),
                        new GradientStop(Color.FromRgb(14, 165, 233), 0.55),
                        new GradientStop(Color.FromRgb(139, 92, 246), 1)
                    }
                }
            };
            var bannerPanel = new StackPanel();
            var titlePanel = new StackPanel { Orientation = Orientation.Horizontal };
            titlePanel.Children.Add(EmojiIcon(icon, 26));
            titlePanel.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 22,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center
            });
            bannerPanel.Children.Add(titlePanel);
            bannerPanel.Children.Add(new TextBlock
            {
                Text = subtitle,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)),
                Margin = new Thickness(0, 3, 0, 0)
            });
            banner.Child = bannerPanel;
            panel.Children.Add(banner);
        }

        private StackPanel AddSection(StackPanel panel, string icon, string title, Color accent)
        {
            _sectionAccent = accent;
            var card = new Border
            {
                Background = new SolidColorBrush(CardBackground),
                BorderBrush = new SolidColorBrush(Color.FromArgb(80, accent.R, accent.G, accent.B)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 12)
            };
            var inner = new StackPanel();
            inner.Children.Add(IconLabel(icon, title, 12));
            var titleText = inner.Children[inner.Children.Count - 1] as TextBlock;
            if (titleText != null)
            {
                titleText.FontWeight = FontWeights.SemiBold;
                titleText.Foreground = new SolidColorBrush(accent);
                titleText.Margin = new Thickness(0, 0, 0, 6);
            }
            card.Child = inner;
            panel.Children.Add(card);
            return inner;
        }

        private void AddCaption(StackPanel parent, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            parent.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = 11,
                Foreground = new SolidColorBrush(CaptionForeground),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            });
        }

        private Slider AddSlider(StackPanel panel, string icon, string label, string description, double min, double max, double value, double tick, Action<double> onChanged, string format = "0.##")
        {
            var header = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            var name = IconLabel(icon, label);
            DockPanel.SetDock(name, Dock.Left);
            header.Children.Add(name);
            var valueText = new TextBlock
            {
                Text = value.ToString(format),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(_sectionAccent),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            header.Children.Add(valueText);
            panel.Children.Add(header);
            AddCaption(panel, description);

            var slider = new Slider
            {
                Minimum = min,
                Maximum = max,
                Value = value,
                TickFrequency = tick,
                IsSnapToTickEnabled = tick >= 1,
                Margin = new Thickness(0, 0, 0, 10)
            };
            slider.ValueChanged += (sender, args) =>
            {
                valueText.Text = slider.Value.ToString(format);
                onChanged(slider.Value);
            };
            ApplySliderAccent(slider, _sectionAccent);
            panel.Children.Add(slider);
            return slider;
        }

        private void ApplySliderAccent(Slider slider, Color accent)
        {
            string key = string.Format("#{0:X2}{1:X2}{2:X2}", accent.R, accent.G, accent.B);
            Style style;
            if (!_sliderStyles.TryGetValue(key, out style))
            {
                style = (Style)XamlReader.Parse(SliderStyleXaml.Replace("@ACCENT@", key));
                _sliderStyles[key] = style;
            }
            slider.Style = style;
        }

        private void AddCheck(StackPanel panel, string icon, string label, string description, bool value, Action<bool> onChanged)
        {
            var check = new CheckBox
            {
                Content = IconLabel(icon, label),
                IsChecked = value,
                FontSize = 13,
                Foreground = Brushes.White,
                Margin = new Thickness(0, 2, 0, 0)
            };
            check.Checked += (sender, args) => onChanged(true);
            check.Unchecked += (sender, args) => onChanged(false);
            panel.Children.Add(check);
            AddCaption(panel, description);
        }

        private void AddSwatches(StackPanel panel, string icon, string label, string description)
        {
            panel.Children.Add(IconLabel(icon, label));
            AddCaption(panel, description);
            _swatchPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            foreach (var preset in AccentPresets)
            {
                var hex = preset.Hex;
                var swatch = new Border
                {
                    Width = 26,
                    Height = 26,
                    Margin = new Thickness(0, 0, 8, 4),
                    CornerRadius = new CornerRadius(13),
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)),
                    BorderBrush = Brushes.Transparent,
                    BorderThickness = new Thickness(2),
                    Cursor = Cursors.Hand,
                    Tag = hex,
                    ToolTip = preset.Name
                };
                swatch.MouseLeftButtonDown += (sender, args) =>
                {
                    _store.Settings.AccentColor = hex;
                    SelectSwatch(hex);
                    ApplyLive();
                };
                _swatches.Add(swatch);
                _swatchPanel.Children.Add(swatch);
            }
            panel.Children.Add(_swatchPanel);
        }

        private void SelectSwatch(string hex)
        {
            foreach (var swatch in _swatches)
            {
                bool selected = string.Equals(swatch.Tag as string, hex, StringComparison.OrdinalIgnoreCase);
                swatch.BorderBrush = selected ? Brushes.White : Brushes.Transparent;
            }
        }

        private Button MakeButton(string text, bool primary, string icon = null)
        {
            UIElement content = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
            if (icon != null)
            {
                var buttonPanel = new StackPanel { Orientation = Orientation.Horizontal };
                buttonPanel.Children.Add(EmojiIcon(icon, 14));
                buttonPanel.Children.Add(content);
                content = buttonPanel;
            }
            return new Button
            {
                Content = content,
                Padding = new Thickness(primary ? 18 : 14, 8, primary ? 18 : 14, 8),
                Background = new SolidColorBrush(primary ? Color.FromRgb(56, 132, 255) : Color.FromRgb(42, 42, 51)),
                Foreground = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(58, 58, 68)),
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };
        }
    }
}
