using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MusicPillWidget
{
    public class MainWindow : Window
    {
        private const double ShadowMargin = 26;
        private const double MinPillWidth = 200;
        private const double MinPillHeight = 64;
        private const double MaxPillWidth = 1400;
        private const double MaxPillHeight = 180;
        private const double MinAspect = 1.5;
        private const double CollapsedWidth = 84;
        private const double CollapsedHeight = 64;
        private const double EdgeHandleSize = 9;
        private const double CornerHandleSize = 16;
        private const int ResizeLeft = 1;
        private const int ResizeTop = 2;
        private const int ResizeRight = 4;
        private const int ResizeBottom = 8;
        private const double MarqueeGap = 48;

        private static readonly Geometry PreviousGeometry = Geometry.Parse("M5 6h2v12H5z M19 6l-8 6 8 6z");
        private static readonly Geometry PlayGeometry = Geometry.Parse("M8 5l11 7-11 7z");
        private static readonly Geometry PauseGeometry = Geometry.Parse("M6 5h4v14H6z M14 5h4v14h-4z");
        private static readonly Geometry NextGeometry = Geometry.Parse("M5 6l8 6-8 6z M19 6h2v12h-2z");
        private static readonly SolidColorBrush PlayingDotBrush = CreateFrozenBrush(Color.FromArgb(255, 48, 209, 88));
        private static readonly SolidColorBrush PausedDotBrush = CreateFrozenBrush(Color.FromArgb(255, 255, 214, 10));

        private readonly SettingsStore _store;
        private readonly AppSettings _settings;
        private readonly MediaService _media = new MediaService();
        private readonly DispatcherTimer _saveTimer;
        private readonly DispatcherTimer _timeTimer;
        private readonly DispatcherTimer _marqueeTimer;

        private Border _pill;
        private SolidColorBrush _pillBrush;
        private Grid _contentGrid;
        private Grid _collapsedPanel;
        private Grid _expandedPanel;
        private ColumnDefinition _artworkColumn;
        private ColumnDefinition _controlsColumn;
        private Border _artworkBorder;
        private Image _artworkImage;
        private Grid _artworkBackgroundHost;
        private Image _artworkBackground;
        private TextBlock _artworkPlaceholder;
        private Grid _artworkHost;
        private TextBlock _titleText;
        private PillTextBlock _artistText;
        private TextBlock _statusText;
        private TextBlock _timeText;
        private TextBlock _marqueeRepeatText;
        private StackPanel _marqueeTrack;
        private Grid _titleAlignHost;
        private ScrollViewer _titleViewport;
        private double _marqueeEndOffset;
        private MediaSnapshot _snapshot;
        private Border _statusDot;
        private Grid _controlsPanel;
        private Grid _infoGrid;
        private Border _previousButton;
        private Border _playPauseButton;
        private Border _nextButton;
        private System.Windows.Shapes.Path _playPauseIcon;
        private Grid _handlesGrid;
        private readonly List<Border> _handles = new List<Border>();
        private ContextMenu _contextMenu;
        private MenuItem _lockMenuItem;
        private MenuItem _topMenuItem;
        private SettingsWindow _settingsWindow;

        private bool _hasMedia;
        private bool _modeInitialized;
        private bool _lastExpanded;
        private double _lastTargetPillWidth;
        private double _lastTargetPillHeight;
        private string _lastMediaKey = string.Empty;
        private byte[] _lastArtworkData;
        private bool _isDragging;
        private bool _isResizing;
        private int _resizeMode;
        private Border _resizeHandle;
        private Point _dragStartCursor;
        private Point _resizeStartCursor;
        private Rect _resizeStartBounds;
        private double _dragStartLeft;
        private double _dragStartTop;
        private bool _isAnimatingSize;
        private bool _isApplyingSettings;
        private DispatcherTimer _sizeTimer;
        private DateTime _animStartTime;
        private double _animStartWidth;
        private double _animStartHeight;
        private double _animStartLeft;
        private double _animStartTop;
        private double _animTargetOuterWidth;
        private double _animTargetOuterHeight;
        private double _animTargetLeft;
        private double _animTargetTop;
        private double _animTargetPillWidth;
        private double _animTargetPillHeight;

        public MainWindow(SettingsStore store)
        {
            _store = store;
            _settings = store.Settings;
            _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            _saveTimer.Tick += (sender, args) =>
            {
                _saveTimer.Stop();
                _store.Save();
            };
            _timeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timeTimer.Tick += (sender, args) => UpdateTimeText();
            _marqueeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            _marqueeTimer.Tick += (sender, args) => OnMarqueeTick();

            _media.SnapshotChanged += OnMediaSnapshot;
            _media.Error += OnMediaError;
            _store.Changed += OnStoreChanged;

            InitializeWindow();
            BuildUi();
            ApplySettings(false);

            Loaded += OnLoaded;
            Closing += OnClosing;
            SizeChanged += OnSizeChanged;
            LocationChanged += OnLocationChanged;
            MouseMove += OnMouseMove;
            MouseLeftButtonUp += OnMouseLeftButtonUp;
        }

        private static SolidColorBrush CreateFrozenBrush(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private static Color ParseAccentColor(string value)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    var color = (Color)ColorConverter.ConvertFromString(value);
                    return color;
                }
            }
            catch
            {
            }
            return Color.FromRgb(13, 13, 19);
        }

        private void OnStoreChanged(object sender, EventArgs e)
        {
            ApplySettings(true);
        }

        private void InitializeWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = _settings.AlwaysOnTop;
            Background = null;
            WindowStartupLocation = WindowStartupLocation.Manual;
            SizeToContent = SizeToContent.Manual;
        }

        private void BuildUi()
        {
            var root = new Grid { Background = null };
            Content = root;

            _pillBrush = new SolidColorBrush(Color.FromArgb(224, 13, 13, 19));
            _pill = new Border
            {
                Margin = new Thickness(ShadowMargin),
                Background = _pillBrush,
                BorderBrush = CreateFrozenBrush(Color.FromArgb(70, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(24),
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 28,
                    ShadowDepth = 0,
                    Opacity = 0.45
                },
                Cursor = _settings.PositionLocked ? Cursors.Arrow : Cursors.SizeAll,
                SnapsToDevicePixels = true
            };
            _pill.MouseLeftButtonDown += OnPillMouseLeftButtonDown;
            _pill.LostMouseCapture += OnMouseCaptureLost;
            _pill.MouseEnter += OnPillMouseEnter;
            _pill.MouseLeave += OnPillMouseLeave;
            BuildContextMenu();
            root.Children.Add(_pill);

            _contentGrid = new Grid { Background = Brushes.Transparent };
            _pill.Child = _contentGrid;
            _artworkBackgroundHost = new Grid
            {
                Background = Brushes.Transparent,
                Visibility = Visibility.Collapsed
            };
            _artworkBackground = new Image
            {
                Stretch = Stretch.UniformToFill,
                Opacity = 0.3,
                IsHitTestVisible = false,
                Effect = new BlurEffect { Radius = 20 }
            };
            _artworkBackgroundHost.Children.Add(_artworkBackground);
            _artworkBackgroundHost.SizeChanged += (sender, args) => UpdateBackgroundClip();
            _contentGrid.Children.Add(_artworkBackgroundHost);
            BuildCollapsedPanel();
            BuildExpandedPanel();
            BuildHandles();
            UpdateContentVisibility();
        }

        private void BuildCollapsedPanel()
        {
            _collapsedPanel = new Grid
            {
                Background = Brushes.Transparent,
                Visibility = Visibility.Collapsed
            };
            var icon = new TextBlock
            {
                Text = "♪",
                FontFamily = new FontFamily("Segoe UI Symbol"),
                FontSize = 26,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                Opacity = 0.92,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _collapsedPanel.Children.Add(icon);
            _contentGrid.Children.Add(_collapsedPanel);
        }

        private void BuildExpandedPanel()
        {
            _expandedPanel = new Grid
            {
                Background = Brushes.Transparent,
                Visibility = Visibility.Collapsed,
                Opacity = 1
            };
            _expandedPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _artworkColumn = _expandedPanel.ColumnDefinitions[0];
            _expandedPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _expandedPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _controlsColumn = _expandedPanel.ColumnDefinitions[2];

            _artworkBorder = new Border
            {
                Width = 48,
                Height = 48,
                Margin = new Thickness(2, 8, 4, 8),
                CornerRadius = new CornerRadius(12),
                Background = CreateFrozenBrush(Color.FromArgb(255, 24, 24, 30)),
                BorderBrush = CreateFrozenBrush(Color.FromArgb(45, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                VerticalAlignment = VerticalAlignment.Center
            };
            _artworkHost = new Grid();
            _artworkImage = new Image
            {
                Stretch = Stretch.UniformToFill,
                Visibility = Visibility.Collapsed
            };
            _artworkPlaceholder = new TextBlock
            {
                Text = "♪",
                FontFamily = new FontFamily("Segoe UI Symbol"),
                FontSize = 22,
                FontWeight = FontWeights.SemiBold,
                Foreground = CreateFrozenBrush(Color.FromArgb(190, 255, 255, 255)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _artworkHost.Children.Add(_artworkImage);
            _artworkHost.Children.Add(_artworkPlaceholder);
            _artworkHost.SizeChanged += (sender, args) => UpdateArtworkClip();
            _artworkBorder.Child = _artworkHost;
            _expandedPanel.Children.Add(_artworkBorder);
            Grid.SetColumn(_artworkBorder, 0);

            var info = new Grid
            {
                Margin = new Thickness(0, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _infoGrid = info;
            info.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            info.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            info.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            info.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _titleText = new TextBlock
            {
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                TextTrimming = TextTrimming.None,
                TextWrapping = TextWrapping.NoWrap,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            _marqueeRepeatText = new TextBlock
            {
                FontSize = _titleText.FontSize,
                FontWeight = _titleText.FontWeight,
                Foreground = _titleText.Foreground,
                TextTrimming = TextTrimming.None,
                TextWrapping = TextWrapping.NoWrap,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(MarqueeGap, 0, 0, 0)
            };
            _marqueeTrack = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            _marqueeTrack.Children.Add(_titleText);
            _marqueeTrack.Children.Add(_marqueeRepeatText);
            _artistText = new PillTextBlock
            {
                FontSize = 11,
                Foreground = CreateFrozenBrush(Color.FromArgb(190, 255, 255, 255)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.Wrap,
                MaxLines = 2,
                Margin = new Thickness(0, 2, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            var statusRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 5, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _statusDot = new Border
            {
                Width = 6,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = PausedDotBrush,
                Margin = new Thickness(0, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _statusText = new TextBlock
            {
                FontSize = 10,
                Foreground = CreateFrozenBrush(Color.FromArgb(150, 255, 255, 255)),
                Text = "Paused",
                VerticalAlignment = VerticalAlignment.Center
            };
            statusRow.Children.Add(_statusDot);
            statusRow.Children.Add(_statusText);

            _timeText = new TextBlock
            {
                FontSize = 10,
                Foreground = CreateFrozenBrush(Color.FromArgb(150, 255, 255, 255)),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            statusRow.Children.Add(_timeText);

            _titleAlignHost = new Grid();
            _titleAlignHost.Children.Add(_marqueeTrack);

            _titleViewport = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                CanContentScroll = false,
                ClipToBounds = true,
                Background = Brushes.Transparent,
                Focusable = false
            };
            _titleViewport.SizeChanged += (sender, args) =>
            {
                _titleAlignHost.MinWidth = _titleViewport.ActualWidth;
                UpdateMarquee();
            };
            _titleViewport.Content = _titleAlignHost;

            info.Children.Add(_titleViewport);
            Grid.SetRow(_titleViewport, 0);
            info.Children.Add(_artistText);
            Grid.SetRow(_artistText, 1);
            info.Children.Add(statusRow);
            Grid.SetRow(statusRow, 2);

            _expandedPanel.Children.Add(info);
            Grid.SetColumn(info, 1);

            _controlsPanel = new Grid
            {
                Width = 116,
                Margin = new Thickness(4, 0, 6, 0),
                Opacity = 0,
                IsHitTestVisible = false,
                Background = Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Top
            };
            var controlsHost = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _previousButton = MakeControlButton(PreviousGeometry);
            _previousButton.MouseLeftButtonDown += (sender, args) => { args.Handled = true; _media.Previous(); };
            _playPauseButton = MakeControlButton(PlayGeometry);
            _playPauseIcon = (System.Windows.Shapes.Path)_playPauseButton.Child;
            _playPauseButton.MouseLeftButtonDown += (sender, args) => { args.Handled = true; _media.PlayPause(); };
            _nextButton = MakeControlButton(NextGeometry);
            _nextButton.MouseLeftButtonDown += (sender, args) => { args.Handled = true; _media.Next(); };
            controlsHost.Children.Add(_previousButton);
            controlsHost.Children.Add(_playPauseButton);
            controlsHost.Children.Add(_nextButton);
            _controlsPanel.Children.Add(controlsHost);
            _expandedPanel.Children.Add(_controlsPanel);
            Grid.SetColumn(_controlsPanel, 2);
            _infoGrid.SizeChanged += (sender, args) => PositionControlsUnderTitle();
            _titleViewport.SizeChanged += (sender, args) => PositionControlsUnderTitle();

            _contentGrid.Children.Add(_expandedPanel);
        }

        private Border MakeControlButton(Geometry icon)
        {
            var path = new System.Windows.Shapes.Path
            {
                Data = icon,
                Fill = Brushes.White,
                Stretch = Stretch.Uniform,
                Width = 15,
                Height = 15,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            var btn = new Border
            {
                Width = 30,
                Height = 30,
                Margin = new Thickness(3, 0, 3, 0),
                CornerRadius = new CornerRadius(15),
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                Child = path,
                ToolTip = null
            };
            var hoverBrush = CreateFrozenBrush(Color.FromArgb(36, 255, 255, 255));
            btn.MouseEnter += (sender, args) => btn.Background = hoverBrush;
            btn.MouseLeave += (sender, args) => btn.Background = Brushes.Transparent;
            return btn;
        }

        private void BuildHandles()
        {
            _handlesGrid = new Grid { Background = null };
            AddHandle(HorizontalAlignment.Left, VerticalAlignment.Stretch, EdgeHandleSize, double.NaN, Cursors.SizeWE, ResizeLeft);
            AddHandle(HorizontalAlignment.Right, VerticalAlignment.Stretch, EdgeHandleSize, double.NaN, Cursors.SizeWE, ResizeRight);
            AddHandle(HorizontalAlignment.Stretch, VerticalAlignment.Top, double.NaN, EdgeHandleSize, Cursors.SizeNS, ResizeTop);
            AddHandle(HorizontalAlignment.Stretch, VerticalAlignment.Bottom, double.NaN, EdgeHandleSize, Cursors.SizeNS, ResizeBottom);
            AddHandle(HorizontalAlignment.Left, VerticalAlignment.Top, CornerHandleSize, CornerHandleSize, Cursors.SizeNWSE, ResizeLeft | ResizeTop);
            AddHandle(HorizontalAlignment.Right, VerticalAlignment.Top, CornerHandleSize, CornerHandleSize, Cursors.SizeNESW, ResizeRight | ResizeTop);
            AddHandle(HorizontalAlignment.Left, VerticalAlignment.Bottom, CornerHandleSize, CornerHandleSize, Cursors.SizeNESW, ResizeLeft | ResizeBottom);
            AddHandle(HorizontalAlignment.Right, VerticalAlignment.Bottom, CornerHandleSize, CornerHandleSize, Cursors.SizeNWSE, ResizeRight | ResizeBottom);
            _contentGrid.Children.Add(_handlesGrid);
            UpdateHandleHitTest();
        }

        private void AddHandle(HorizontalAlignment horizontal, VerticalAlignment vertical, double width, double height, Cursor cursor, int mode)
        {
            var handle = new Border
            {
                Width = double.IsNaN(width) ? double.NaN : width,
                Height = double.IsNaN(height) ? double.NaN : height,
                HorizontalAlignment = horizontal,
                VerticalAlignment = vertical,
                Background = Brushes.Transparent,
                Cursor = cursor,
                IsHitTestVisible = false
            };
            handle.MouseLeftButtonDown += (sender, args) => BeginResize(mode, handle, args);
            handle.LostMouseCapture += OnMouseCaptureLost;
            _handlesGrid.Children.Add(handle);
            _handles.Add(handle);
        }

        private void BuildContextMenu()
        {
            _contextMenu = new ContextMenu();
            var settingsItem = new MenuItem { Header = "Settings" };
            settingsItem.Click += (sender, args) => OpenSettings();
            _contextMenu.Items.Add(settingsItem);
            _contextMenu.Items.Add(new Separator());

            _lockMenuItem = new MenuItem { Header = "Lock position", IsCheckable = true, IsChecked = _settings.PositionLocked };
            _lockMenuItem.Click += (sender, args) =>
            {
                _settings.PositionLocked = !_settings.PositionLocked;
                _store.NotifyChanged();
            };
            _contextMenu.Items.Add(_lockMenuItem);

            _topMenuItem = new MenuItem { Header = "Always on top", IsCheckable = true, IsChecked = _settings.AlwaysOnTop };
            _topMenuItem.Click += (sender, args) =>
            {
                _settings.AlwaysOnTop = !_settings.AlwaysOnTop;
                _store.NotifyChanged();
            };
            _contextMenu.Items.Add(_topMenuItem);
            _contextMenu.Items.Add(new Separator());

            var quitItem = new MenuItem { Header = "Quit" };
            quitItem.Click += (sender, args) => Close();
            _contextMenu.Items.Add(quitItem);
            _pill.ContextMenu = _contextMenu;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            ApplyLayout(false);
            _media.Start();
        }

        private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _saveTimer.Stop();
            _timeTimer.Stop();
            _marqueeTimer.Stop();
            StopSizeAnimation();
            _store.Changed -= OnStoreChanged;
            _media.SnapshotChanged -= OnMediaSnapshot;
            _media.Error -= OnMediaError;
            PersistAll();
            _media.Dispose();
        }

        public void ApplySettings(bool animate, bool persistImmediately = true)
        {
            _isApplyingSettings = true;
            try
            {
                Topmost = _settings.AlwaysOnTop;
                byte alpha = (byte)Math.Max(90, Math.Min(255, _settings.Opacity * 255));
                Color accent = ParseAccentColor(_settings.AccentColor);
                _pillBrush.Color = Color.FromArgb(alpha, accent.R, accent.G, accent.B);
                _artworkBackground.Opacity = _settings.BackdropOpacity;
                if (_lockMenuItem != null)
                {
                    _lockMenuItem.IsChecked = _settings.PositionLocked;
                }
                if (_topMenuItem != null)
                {
                    _topMenuItem.IsChecked = _settings.AlwaysOnTop;
                }
                _artworkBorder.Visibility = _settings.ShowArtwork ? Visibility.Visible : Visibility.Collapsed;
                if (_snapshot != null)
                {
                    UpdateArtwork(_snapshot.ArtworkData);
                }
                UpdateControlsVisibility();
                _pill.Cursor = _settings.PositionLocked ? Cursors.Arrow : Cursors.SizeAll;
                UpdateHandleHitTest();
                UpdatePillMetrics();
                if (_hasMedia && _modeInitialized)
                {
                    ApplyLayout(animate);
                }
                if (persistImmediately)
                {
                    _store.Save();
                }
                else
                {
                    ScheduleSave();
                }
            }
            finally
            {
                _isApplyingSettings = false;
            }
        }

        public void ResetLayout()
        {
            _settings.Width = 460;
            _settings.Height = 96;
            _settings.AnchorX = SystemParameters.VirtualScreenWidth / 2;
            _settings.AnchorY = SystemParameters.VirtualScreenHeight / 3;
            _settings.HasPosition = true;
            _store.Save();
            _modeInitialized = false;
            ApplySettings(true, false);
            ApplyLayout(false);
        }

        private void OpenSettings()
        {
            if (_settingsWindow != null && _settingsWindow.IsLoaded)
            {
                _settingsWindow.Activate();
                return;
            }
            _settingsWindow = new SettingsWindow(_store, this);
            _settingsWindow.Closed += (sender, args) => _settingsWindow = null;
            _settingsWindow.Show();
        }

        private void ApplyLayout(bool animate)
        {
            bool expanded = _hasMedia;
            double pillWidth;
            double pillHeight;
            if (expanded)
            {
                NormalizeExpandedSize(_settings.Width, _settings.Height, out pillWidth, out pillHeight);
            }
            else
            {
                pillWidth = CollapsedWidth;
                pillHeight = CollapsedHeight;
            }

            if (!_modeInitialized)
            {
                SetPillSizeImmediate(pillWidth, pillHeight);
                _modeInitialized = true;
                _lastExpanded = expanded;
                _lastTargetPillWidth = pillWidth;
                _lastTargetPillHeight = pillHeight;
                UpdateContentVisibility();
                UpdateHandleHitTest();
                return;
            }

            bool sizeChanged = Math.Abs(pillWidth - _lastTargetPillWidth) > 0.5 || Math.Abs(pillHeight - _lastTargetPillHeight) > 0.5;
            if (expanded != _lastExpanded || sizeChanged)
            {
                AnimateToPillSize(pillWidth, pillHeight, animate);
                _lastExpanded = expanded;
                _lastTargetPillWidth = pillWidth;
                _lastTargetPillHeight = pillHeight;
            }
            UpdateContentVisibility();
            UpdateHandleHitTest();
        }

        private void SetPillSizeImmediate(double pillWidth, double pillHeight)
        {
            StopSizeAnimation();
            double outerWidth = pillWidth + ShadowMargin * 2;
            double outerHeight = pillHeight + ShadowMargin * 2;
            double centerX;
            double centerY;
            if (_settings.HasPosition)
            {
                centerX = _settings.AnchorX;
                centerY = _settings.AnchorY;
            }
            else
            {
                centerX = SystemParameters.VirtualScreenWidth / 2;
                centerY = SystemParameters.VirtualScreenHeight / 3;
            }
            double left = centerX - pillWidth / 2 - ShadowMargin;
            double top = centerY - pillHeight / 2 - ShadowMargin;

            _isApplyingSettings = true;
            try
            {
                Width = outerWidth;
                Height = outerHeight;
                Left = left;
                Top = top;
                ClampPillToScreen();
            }
            finally
            {
                _isApplyingSettings = false;
            }
            _settings.HasPosition = true;
            PersistPosition();
        }

        private void AnimateToPillSize(double pillWidth, double pillHeight, bool animate)
        {
            double outerWidth = pillWidth + ShadowMargin * 2;
            double outerHeight = pillHeight + ShadowMargin * 2;
            double currentPillLeft = Left + ShadowMargin;
            double currentPillTop = Top + ShadowMargin;
            double currentPillWidth = Math.Max(1, Width - ShadowMargin * 2);
            double currentPillHeight = Math.Max(1, Height - ShadowMargin * 2);
            double centerX = currentPillLeft + currentPillWidth / 2;
            double centerY = currentPillTop + currentPillHeight / 2;
            double targetLeft = centerX - pillWidth / 2 - ShadowMargin;
            double targetTop = centerY - pillHeight / 2 - ShadowMargin;

            StopSizeAnimation();
            if (!animate || (Math.Abs(Width - outerWidth) < 0.5 && Math.Abs(Height - outerHeight) < 0.5 && Math.Abs(Left - targetLeft) < 0.5 && Math.Abs(Top - targetTop) < 0.5))
            {
                _isApplyingSettings = true;
                try
                {
                    Width = outerWidth;
                    Height = outerHeight;
                    Left = targetLeft;
                    Top = targetTop;
                    ClampPillToScreen();
                }
                finally
                {
                    _isApplyingSettings = false;
                }
                if (_hasMedia)
                {
                    _settings.Width = pillWidth;
                    _settings.Height = pillHeight;
                }
                PersistPosition();
                return;
            }

            _isAnimatingSize = true;
            _animStartTime = DateTime.Now;
            _animStartWidth = Width;
            _animStartHeight = Height;
            _animStartLeft = Left;
            _animStartTop = Top;
            _animTargetOuterWidth = outerWidth;
            _animTargetOuterHeight = outerHeight;
            _animTargetLeft = targetLeft;
            _animTargetTop = targetTop;
            _animTargetPillWidth = pillWidth;
            _animTargetPillHeight = pillHeight;
            if (_sizeTimer == null)
            {
                _sizeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
                _sizeTimer.Tick += OnSizeAnimationTick;
            }
            _sizeTimer.Start();
        }

        private void OnSizeAnimationTick(object sender, EventArgs e)
        {
            double elapsed = (DateTime.Now - _animStartTime).TotalMilliseconds;
            double t = Math.Min(1.0, elapsed / 230.0);
            double eased = 1.0 - Math.Pow(1.0 - t, 3.0);
            Width = Lerp(_animStartWidth, _animTargetOuterWidth, eased);
            Height = Lerp(_animStartHeight, _animTargetOuterHeight, eased);
            Left = Lerp(_animStartLeft, _animTargetLeft, eased);
            Top = Lerp(_animStartTop, _animTargetTop, eased);
            if (t < 1.0)
            {
                return;
            }

            _sizeTimer.Stop();
            _isAnimatingSize = false;
            Width = _animTargetOuterWidth;
            Height = _animTargetOuterHeight;
            Left = _animTargetLeft;
            Top = _animTargetTop;
            ClampPillToScreen();
            if (_hasMedia)
            {
                _settings.Width = _animTargetPillWidth;
                _settings.Height = _animTargetPillHeight;
            }
            PersistAll();
        }

        private static double Lerp(double from, double to, double t)
        {
            return from + (to - from) * t;
        }

        private void StopSizeAnimation()
        {
            if (_sizeTimer != null)
            {
                _sizeTimer.Stop();
            }
            _isAnimatingSize = false;
        }

        private void CompleteSizeAnimation()
        {
            if (!_isAnimatingSize)
            {
                return;
            }

            StopSizeAnimation();
            _isApplyingSettings = true;
            try
            {
                Width = _animTargetOuterWidth;
                Height = _animTargetOuterHeight;
                Left = _animTargetLeft;
                Top = _animTargetTop;
                ClampPillToScreen();
            }
            finally
            {
                _isApplyingSettings = false;
            }

            if (_hasMedia)
            {
                _settings.Width = _animTargetPillWidth;
                _settings.Height = _animTargetPillHeight;
            }
            PersistAll();
        }

        private static void NormalizeExpandedSize(double width, double height, out double pillWidth, out double pillHeight)
        {
            pillHeight = Math.Max(MinPillHeight, Math.Min(MaxPillHeight, height));
            double minWidth = Math.Max(MinPillWidth, pillHeight * MinAspect);
            pillWidth = Math.Max(minWidth, Math.Min(MaxPillWidth, width));
            double maxHeight = pillWidth / MinAspect;
            if (pillHeight > maxHeight)
            {
                pillHeight = maxHeight;
            }
        }

        private void UpdateContentVisibility()
        {
            bool expanded = _hasMedia && _modeInitialized ? _lastExpanded : _hasMedia;
            _expandedPanel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            _collapsedPanel.Visibility = expanded ? Visibility.Collapsed : Visibility.Visible;
            _artworkBackgroundHost.Visibility = expanded && _settings.BlurredBackground ? Visibility.Visible : Visibility.Collapsed;
            UpdateControlsVisibility();
        }

        private void PositionControlsUnderTitle()
        {
            if (_controlsPanel == null || _infoGrid == null || _titleViewport == null
                || _infoGrid.ActualHeight <= 0 || _expandedPanel.ActualHeight <= 0)
            {
                return;
            }
            var topLeft = _infoGrid.TransformToAncestor(_expandedPanel).Transform(new Point(0, 0));
            double y = topLeft.Y + _titleViewport.ActualHeight + 4;
            _controlsPanel.Margin = new Thickness(4, Math.Max(0, y), 6, 0);
        }

        private void UpdateControlsVisibility()
        {
            bool show = _hasMedia && _settings.ShowControls;
            _controlsPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (!show)
            {
                _controlsPanel.Opacity = 0;
                _controlsPanel.IsHitTestVisible = false;
            }
        }

        private void UpdateHandleHitTest()
        {
            bool active = _hasMedia && !_settings.PositionLocked;
            foreach (var handle in _handles)
            {
                handle.IsHitTestVisible = active;
            }
        }

        private void OnPillMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left || _settings.PositionLocked || _isResizing)
            {
                return;
            }
            CompleteSizeAnimation();
            _isDragging = true;
            _dragStartCursor = GetScreenPosition(e);
            _dragStartLeft = Left;
            _dragStartTop = Top;
            _pill.CaptureMouse();
            e.Handled = true;
        }

        private void OnPillMouseEnter(object sender, MouseEventArgs e)
        {
            if (!_hasMedia || !_settings.ShowControls)
            {
                return;
            }
            _controlsPanel.IsHitTestVisible = true;
            AnimateOpacity(_controlsPanel, 1, 140);
        }

        private void OnPillMouseLeave(object sender, MouseEventArgs e)
        {
            if (_controlsPanel == null)
            {
                return;
            }
            _controlsPanel.IsHitTestVisible = false;
            AnimateOpacity(_controlsPanel, 0, 140);
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (_isDragging)
            {
                var cursor = GetScreenPosition(e);
                Left = _dragStartLeft + cursor.X - _dragStartCursor.X;
                Top = _dragStartTop + cursor.Y - _dragStartCursor.Y;
            }
            else if (_isResizing)
            {
                var cursor = GetScreenPosition(e);
                ApplyResize(cursor.X - _resizeStartCursor.X, cursor.Y - _resizeStartCursor.Y);
            }
        }

        private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDragging)
            {
                _isDragging = false;
                _pill.ReleaseMouseCapture();
                ClampPillToScreen();
                PersistPosition();
            }
            if (_isResizing)
            {
                _isResizing = false;
                _resizeMode = 0;
                if (_resizeHandle != null)
                {
                    _resizeHandle.ReleaseMouseCapture();
                    _resizeHandle = null;
                }
                PersistAll();
            }
        }

        private void OnMouseCaptureLost(object sender, MouseEventArgs e)
        {
            if (_isDragging && !_pill.IsMouseCaptured)
            {
                _isDragging = false;
                ClampPillToScreen();
                PersistPosition();
            }

            if (_isResizing && (_resizeHandle == null || !_resizeHandle.IsMouseCaptured))
            {
                _isResizing = false;
                _resizeMode = 0;
                _resizeHandle = null;
                ClampPillToScreen();
                PersistAll();
            }
        }

        private void BeginResize(int mode, Border handle, MouseButtonEventArgs e)
        {
            if (!_hasMedia || _settings.PositionLocked)
            {
                return;
            }
            CompleteSizeAnimation();
            _isResizing = true;
            _resizeMode = mode;
            _resizeHandle = handle;
            _resizeStartCursor = GetScreenPosition(e);
            _resizeStartBounds = new Rect(Left, Top, Width, Height);
            handle.CaptureMouse();
            e.Handled = true;
        }

        private void ApplyResize(double deltaX, double deltaY)
        {
            double left = _resizeStartBounds.Left;
            double top = _resizeStartBounds.Top;
            double width = _resizeStartBounds.Width;
            double height = _resizeStartBounds.Height;

            if ((_resizeMode & ResizeLeft) != 0)
            {
                left += deltaX;
                width -= deltaX;
            }
            if ((_resizeMode & ResizeRight) != 0)
            {
                width += deltaX;
            }
            if ((_resizeMode & ResizeTop) != 0)
            {
                top += deltaY;
                height -= deltaY;
            }
            if ((_resizeMode & ResizeBottom) != 0)
            {
                height += deltaY;
            }

            double minOuterWidth = MinPillWidth + ShadowMargin * 2;
            double minOuterHeight = MinPillHeight + ShadowMargin * 2;
            if (width < minOuterWidth)
            {
                double diff = minOuterWidth - width;
                if ((_resizeMode & ResizeLeft) != 0)
                {
                    left -= diff;
                }
                width = minOuterWidth;
            }
            if (height < minOuterHeight)
            {
                double diff = minOuterHeight - height;
                if ((_resizeMode & ResizeTop) != 0)
                {
                    top -= diff;
                }
                height = minOuterHeight;
            }

            double pillWidth = width - ShadowMargin * 2;
            double pillHeight = height - ShadowMargin * 2;
            double maxPillWidth = MaxPillWidth;
            if (pillWidth > maxPillWidth)
            {
                double excess = pillWidth - maxPillWidth;
                pillWidth = maxPillWidth;
                width = pillWidth + ShadowMargin * 2;
                if ((_resizeMode & ResizeLeft) != 0)
                {
                    left += excess;
                }
            }
            if (pillHeight > MaxPillHeight)
            {
                double excess = pillHeight - MaxPillHeight;
                pillHeight = MaxPillHeight;
                height = pillHeight + ShadowMargin * 2;
                if ((_resizeMode & ResizeTop) != 0)
                {
                    top += excess;
                }
            }
            double maxPillHeight = pillWidth / MinAspect;
            if (pillHeight > maxPillHeight)
            {
                double excess = pillHeight - maxPillHeight;
                pillHeight = maxPillHeight;
                height = pillHeight + ShadowMargin * 2;
                if ((_resizeMode & ResizeTop) != 0)
                {
                    top += excess;
                }
            }

            double virtualWidth = SystemParameters.VirtualScreenWidth;
            double virtualHeight = SystemParameters.VirtualScreenHeight;
            if (width > virtualWidth - ShadowMargin * 2)
            {
                width = Math.Max(minOuterWidth, virtualWidth - ShadowMargin * 2);
            }
            if (height > virtualHeight - ShadowMargin * 2)
            {
                height = Math.Max(minOuterHeight, virtualHeight - ShadowMargin * 2);
            }

            _isApplyingSettings = true;
            try
            {
                Width = width;
                Height = height;
                Left = left;
                Top = top;
                ClampPillToScreen();
            }
            finally
            {
                _isApplyingSettings = false;
            }
        }

        private void ClampPillToScreen()
        {
            double pillWidth = Math.Max(1, Width - ShadowMargin * 2);
            double pillHeight = Math.Max(1, Height - ShadowMargin * 2);
            double pillLeft = Left + ShadowMargin;
            double pillTop = Top + ShadowMargin;
            double virtualLeft = SystemParameters.VirtualScreenLeft;
            double virtualTop = SystemParameters.VirtualScreenTop;
            double virtualWidth = SystemParameters.VirtualScreenWidth;
            double virtualHeight = SystemParameters.VirtualScreenHeight;
            const double minVisible = 48;

            if (pillLeft + pillWidth < virtualLeft + minVisible)
            {
                pillLeft = virtualLeft + minVisible - pillWidth;
            }
            if (pillLeft > virtualLeft + virtualWidth - minVisible)
            {
                pillLeft = virtualLeft + virtualWidth - minVisible;
            }
            if (pillTop + pillHeight < virtualTop + minVisible)
            {
                pillTop = virtualTop + minVisible - pillHeight;
            }
            if (pillTop > virtualTop + virtualHeight - minVisible)
            {
                pillTop = virtualTop + virtualHeight - minVisible;
            }

            Left = pillLeft - ShadowMargin;
            Top = pillTop - ShadowMargin;
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdatePillMetrics();
            ScheduleSave();
            if (_hasMedia && !_isAnimatingSize && !_isApplyingSettings && !_isResizing)
            {
                _settings.Width = CurrentPillWidth;
                _settings.Height = CurrentPillHeight;
                ScheduleSave();
            }
        }

        private void OnLocationChanged(object sender, EventArgs e)
        {
            ScheduleSave();
            if (!_isAnimatingSize && !_isApplyingSettings && !_isDragging && !_isResizing)
            {
                PersistPosition();
            }
        }

        private double CurrentPillWidth
        {
            get { return Math.Max(1, Width - ShadowMargin * 2); }
        }

        private double CurrentPillHeight
        {
            get { return Math.Max(1, Height - ShadowMargin * 2); }
        }

        private void UpdatePillMetrics()
        {
            if (_pill == null || _pill.ActualHeight <= 0)
            {
                return;
            }
            double radius = Math.Min(_pill.ActualWidth, _pill.ActualHeight) / 2 * _settings.PillRoundness;
            _pill.CornerRadius = new CornerRadius(Math.Max(0, radius));
            UpdateBackgroundClip();
            double maxArtwork = Math.Max(24, _pill.ActualHeight - 8);
            double artwork = Math.Min(maxArtwork, Math.Max(24, _pill.ActualHeight * 0.78 * _settings.ArtworkScale));
            _artworkBorder.Width = artwork;
            _artworkBorder.Height = artwork;
            double artworkVMargin = Math.Max(2, (_pill.ActualHeight - artwork) / 2);
            double contentLeft = Math.Max(0, 2 + _settings.ContentOffsetX);
            _artworkBorder.Margin = new Thickness(contentLeft, artworkVMargin, 4, artworkVMargin);
            if (_infoGrid != null)
            {
                _infoGrid.Margin = new Thickness(Math.Max(0, _settings.ContentOffsetX), 0, 4, 0);
            }
            double cornerRadius = _settings.ArtworkRounded ? artwork * _settings.ArtworkRoundness : 0;
            _artworkBorder.CornerRadius = new CornerRadius(Math.Max(0, cornerRadius));
            UpdateArtworkClip();
            _artworkPlaceholder.FontSize = Math.Max(14, artwork * 0.42);
            _artistText.MaxLines = _pill.ActualHeight >= 82 ? 2 : 1;
            double controlsWidth = Math.Max(108, Math.Min(160, _pill.ActualHeight * 1.45));
            _controlsPanel.Width = controlsWidth;
            double fontScale = _settings.FontScale;
            _titleText.FontSize = Math.Max(10, _pill.ActualHeight * 0.15 * fontScale);
            _artistText.FontSize = Math.Max(9, _pill.ActualHeight * 0.115 * fontScale);
            _statusText.FontSize = Math.Max(8, 10 * fontScale);
            _timeText.FontSize = Math.Max(8, 10 * fontScale);
            _artistText.RefreshMaxLines();
            UpdateMarquee();
        }

        private void UpdateBackgroundClip()
        {
            if (_artworkBackgroundHost == null || _artworkBackgroundHost.ActualWidth <= 0 || _artworkBackgroundHost.ActualHeight <= 0)
            {
                return;
            }
            double radius = _pill != null
                ? Math.Max(0, _pill.CornerRadius.TopLeft - _pill.BorderThickness.Left)
                : 0;
            var clip = new RectangleGeometry(
                new Rect(0, 0, _artworkBackgroundHost.ActualWidth, _artworkBackgroundHost.ActualHeight), radius, radius);
            clip.Freeze();
            _artworkBackgroundHost.Clip = clip;
        }

        private void UpdateArtworkClip()
        {
            if (_artworkHost == null || _artworkHost.ActualWidth <= 0 || _artworkHost.ActualHeight <= 0)
            {
                return;
            }
            double radius = _settings.ArtworkRounded
                ? Math.Min(_artworkHost.ActualWidth, _artworkHost.ActualHeight) * _settings.ArtworkRoundness
                : 0;
            var clip = new RectangleGeometry(
                new Rect(0, 0, _artworkHost.ActualWidth, _artworkHost.ActualHeight), radius, radius);
            clip.Freeze();
            _artworkHost.Clip = clip;
        }

        private void ScheduleSave()
        {
            if (!_saveTimer.IsEnabled)
            {
                _saveTimer.Start();
            }
        }

        private void PersistPosition()
        {
            _settings.AnchorX = Left + ShadowMargin + CurrentPillWidth / 2;
            _settings.AnchorY = Top + ShadowMargin + CurrentPillHeight / 2;
            _settings.HasPosition = true;
            ScheduleSave();
        }

        private void PersistAll()
        {
            if (_hasMedia && _modeInitialized && !_isAnimatingSize)
            {
                double width;
                double height;
                NormalizeExpandedSize(CurrentPillWidth, CurrentPillHeight, out width, out height);
                _settings.Width = width;
                _settings.Height = height;
            }
            _settings.AnchorX = Left + ShadowMargin + CurrentPillWidth / 2;
            _settings.AnchorY = Top + ShadowMargin + CurrentPillHeight / 2;
            _settings.HasPosition = true;
            _store.Save();
        }

        private void OnMediaSnapshot(object sender, MediaSnapshot snapshot)
        {
            Dispatcher.BeginInvoke(new Action(() => ApplySnapshot(snapshot)));
        }

        private void ApplySnapshot(MediaSnapshot snapshot)
        {
            bool wasExpanded = _lastExpanded;
            _hasMedia = snapshot != null && snapshot.HasMedia;
            _snapshot = snapshot;
            if (_timeTimer != null)
            {
                if (_hasMedia && snapshot != null && snapshot.HasTimeline)
                {
                    _timeTimer.Start();
                }
                else
                {
                    _timeTimer.Stop();
                }
            }
            bool songChanged = snapshot == null || snapshot.Key != _lastMediaKey;
            _lastMediaKey = snapshot != null ? snapshot.Key : string.Empty;

            if (_hasMedia)
            {
                if (songChanged)
                {
                    _expandedPanel.Opacity = 0;
                }
                UpdateMediaVisuals(snapshot);
                if (songChanged)
                {
                    AnimateOpacity(_expandedPanel, 1, 180);
                }
            }
            else
            {
                _lastMediaKey = string.Empty;
                _lastArtworkData = null;
                _titleText.ToolTip = null;
                UpdateMarquee();
            }

            ApplyLayout(true);
            if (_hasMedia != wasExpanded)
            {
                UpdateContentVisibility();
            }
        }

        private void UpdateMediaVisuals(MediaSnapshot snapshot)
        {
            _titleText.Text = snapshot.Title ?? string.Empty;
            _titleText.ToolTip = string.IsNullOrWhiteSpace(snapshot.Title) ? null : snapshot.Title;
            string artist = snapshot.Artist;
            if (string.IsNullOrWhiteSpace(artist))
            {
                artist = string.IsNullOrWhiteSpace(snapshot.AlbumTitle) ? snapshot.AppId : snapshot.AlbumTitle;
            }
            _artistText.Text = artist ?? string.Empty;
            _statusText.Text = snapshot.IsPlaying ? "Playing" : "Paused";
            _statusDot.Background = snapshot.IsPlaying ? PlayingDotBrush : PausedDotBrush;
            SetPlayPauseIcon(snapshot.IsPlaying);
            SetButtonState(_previousButton, snapshot.CanPrevious);
            SetButtonState(_playPauseButton, snapshot.CanPlayPause);
            SetButtonState(_nextButton, snapshot.CanNext);
            _pill.ToolTip = null;
            UpdateArtwork(snapshot.ArtworkData);
            UpdateTimeText();
            UpdateMarquee();
        }

        private void UpdateTimeText()
        {
            if (_timeText == null)
            {
                return;
            }
            var snapshot = _snapshot;
            if (!_hasMedia || snapshot == null || !snapshot.HasTimeline || snapshot.DurationSeconds <= 0)
            {
                _timeText.Text = string.Empty;
                return;
            }

            double rate = snapshot.IsPlaying ? (snapshot.TimelineRate > 0 ? snapshot.TimelineRate : 1.0) : 0.0;
            double elapsed = (DateTime.UtcNow - snapshot.TimelineLastUpdatedUtc).TotalSeconds * rate;
            double position = Math.Min(snapshot.DurationSeconds, Math.Max(0, snapshot.PositionSeconds + elapsed));
            _timeText.Text = FormatTime(position) + " / " + FormatTime(snapshot.DurationSeconds);
        }

        private static string FormatTime(double seconds)
        {
            if (seconds < 0)
            {
                seconds = 0;
            }
            var time = TimeSpan.FromSeconds(seconds);
            if (time.TotalHours >= 1)
            {
                return string.Format("{0}:{1:00}:{2:00}", (int)time.TotalHours, time.Minutes, time.Seconds);
            }
            return string.Format("{0}:{1:00}", (int)time.TotalMinutes, time.Seconds);
        }

        private DateTime _marqueeHoldUntil;
        private string _lastMarqueeTitle = string.Empty;
        private double _lastMarqueeViewWidth = -1;
        private double _lastMarqueeScrollWidth = -1;
        private double _lastMarqueeFontSize = -1;

        private void UpdateMarquee()
        {
            if (_titleViewport == null || _titleText == null)
            {
                return;
            }
            if (!_hasMedia || string.IsNullOrEmpty(_titleText.Text))
            {
                _lastMarqueeTitle = string.Empty;
                _lastMarqueeViewWidth = -1;
                _lastMarqueeScrollWidth = -1;
                _lastMarqueeFontSize = -1;
                _marqueeRepeatText.Text = string.Empty;
                _marqueeRepeatText.Visibility = Visibility.Collapsed;
                _titleViewport.ScrollToHorizontalOffset(0);
                _titleText.BeginAnimation(UIElement.OpacityProperty, null);
                _titleText.Opacity = 1;
                _marqueeTimer.Stop();
                return;
            }

            double viewWidth = Math.Max(0, _titleViewport.ActualWidth);
            if (viewWidth <= 0)
            {
                return;
            }

            _titleViewport.UpdateLayout();
            double titleWidth = Math.Max(0, _titleText.ActualWidth);
            bool marqueeNeeded = titleWidth > viewWidth + 1;

            if (marqueeNeeded)
            {
                _marqueeRepeatText.Text = _titleText.Text;
                _marqueeRepeatText.FontSize = _titleText.FontSize;
                _marqueeRepeatText.Visibility = Visibility.Visible;
            }
            else
            {
                _marqueeRepeatText.Text = string.Empty;
                _marqueeRepeatText.Visibility = Visibility.Collapsed;
            }
            _titleViewport.UpdateLayout();
            double scrollWidth = Math.Max(0, _titleViewport.ScrollableWidth);

            // Avoid restarting the scroll cycle on minor size-animation ticks for the same song & width
            if (_titleText.Text == _lastMarqueeTitle
                && Math.Abs(viewWidth - _lastMarqueeViewWidth) < 2.0
                && Math.Abs(scrollWidth - _lastMarqueeScrollWidth) < 2.0
                && Math.Abs(_titleText.FontSize - _lastMarqueeFontSize) < 0.1
                && _marqueeTimer.IsEnabled)
            {
                return;
            }

            _lastMarqueeTitle = _titleText.Text;
            _lastMarqueeViewWidth = viewWidth;
            _lastMarqueeScrollWidth = scrollWidth;
            _lastMarqueeFontSize = _titleText.FontSize;

            _titleViewport.ScrollToHorizontalOffset(0);
            _titleText.BeginAnimation(UIElement.OpacityProperty, null);
            _titleText.Opacity = 1;
            _marqueeHoldUntil = DateTime.UtcNow.AddMilliseconds(1200);

            if (!marqueeNeeded)
            {
                _marqueeTimer.Stop();
                _titleViewport.ScrollToHorizontalOffset(0);
                return;
            }

            // One full copy plus the gap is the repeat distance. The second copy
            // keeps the viewport filled when the offset wraps back to zero.
            _marqueeEndOffset = titleWidth + MarqueeGap;
            if (!_marqueeTimer.IsEnabled)
            {
                _marqueeTimer.Start();
            }
        }

        private void OnMarqueeTick()
        {
            if (_titleViewport == null || _titleText == null)
            {
                _marqueeTimer.Stop();
                return;
            }
            DateTime now = DateTime.UtcNow;
            if (now < _marqueeHoldUntil)
            {
                return;
            }

            double cycleWidth = _marqueeEndOffset;
            if (cycleWidth <= 1 || _titleViewport.ScrollableWidth + 1 < cycleWidth)
            {
                _titleViewport.ScrollToHorizontalOffset(0);
                _marqueeTimer.Stop();
                return;
            }

            double next = _titleViewport.HorizontalOffset + 1.5;
            if (next >= cycleWidth)
            {
                next -= cycleWidth;
            }
            _titleViewport.ScrollToHorizontalOffset(next);
        }

        private void SetPlayPauseIcon(bool playing)
        {
            _playPauseIcon.Data = playing ? PauseGeometry : PlayGeometry;
        }

        private static void SetButtonState(Border button, bool enabled)
        {
            button.Opacity = enabled ? 1 : 0.38;
            button.IsHitTestVisible = enabled;
        }

        private void UpdateArtwork(byte[] data)
        {
            if (!_settings.ShowArtwork || data == null || data.Length == 0)
            {
                _lastArtworkData = null;
                _artworkImage.Source = null;
                _artworkBackground.Source = null;
                _artworkImage.Visibility = Visibility.Collapsed;
                _artworkPlaceholder.Visibility = Visibility.Visible;
                return;
            }

            if (_artworkImage.Source != null && MediaService.BytesEqual(_lastArtworkData, data))
            {
                _artworkBackground.Source = _artworkImage.Source;
                _artworkImage.Visibility = Visibility.Visible;
                _artworkPlaceholder.Visibility = Visibility.Collapsed;
                return;
            }

            try
            {
                using (var ms = new MemoryStream(data))
                {
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.StreamSource = ms;
                    image.EndInit();
                    image.Freeze();
                    _artworkImage.Source = image;
                    _artworkBackground.Source = image;
                    _artworkImage.Visibility = Visibility.Visible;
                    _artworkPlaceholder.Visibility = Visibility.Collapsed;
                    _lastArtworkData = data;
                }
            }
            catch
            {
                _lastArtworkData = null;
                _artworkImage.Source = null;
                _artworkBackground.Source = null;
                _artworkImage.Visibility = Visibility.Collapsed;
                _artworkPlaceholder.Visibility = Visibility.Visible;
            }
        }

        private void AnimateOpacity(UIElement element, double to, int milliseconds)
        {
            var animation = new DoubleAnimation
            {
                To = to,
                Duration = TimeSpan.FromMilliseconds(milliseconds),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            element.BeginAnimation(UIElement.OpacityProperty, animation);
        }

        private void OnMediaError(object sender, Exception ex)
        {
            Program.LogError(ex);
        }

        private Point GetScreenPosition(MouseEventArgs e)
        {
            return PointToScreen(e.GetPosition(this));
        }
    }
}
