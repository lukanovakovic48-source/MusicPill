using System.Windows;
using System.Windows.Controls;

namespace MusicPillWidget
{
    /// <summary>
    /// TextBlock shim providing the UWP-style MaxLines property on .NET Framework.
    /// Caps the element height at MaxLines line heights and clips overflow.
    /// Call RefreshMaxLines() after changing font properties.
    /// </summary>
    public class PillTextBlock : TextBlock
    {
        public static readonly DependencyProperty MaxLinesProperty =
            DependencyProperty.Register(
                "MaxLines",
                typeof(int),
                typeof(PillTextBlock),
                new FrameworkPropertyMetadata(0, OnMaxLinesChanged));

        public int MaxLines
        {
            get { return (int)GetValue(MaxLinesProperty); }
            set { SetValue(MaxLinesProperty, value); }
        }

        private static void OnMaxLinesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((PillTextBlock)d).UpdateCap();
        }

        public void RefreshMaxLines()
        {
            UpdateCap();
        }

        private void UpdateCap()
        {
            if (MaxLines <= 0)
            {
                MaxHeight = double.PositiveInfinity;
                ClipToBounds = false;
                return;
            }
            MaxHeight = MaxLines * GetLineHeight();
            ClipToBounds = true;
        }

        private double GetLineHeight()
        {
            var probe = new TextBlock
            {
                Text = " ",
                FontFamily = FontFamily,
                FontSize = FontSize,
                FontStyle = FontStyle,
                FontWeight = FontWeight,
                FontStretch = FontStretch,
                LineHeight = LineHeight,
                LineStackingStrategy = LineStackingStrategy
            };
            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return probe.DesiredSize.Height;
        }
    }
}
