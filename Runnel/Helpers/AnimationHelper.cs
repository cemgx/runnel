using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Runnel.Helpers;

public static class AnimationHelper
{
    private static readonly IEasingFunction EaseOut = new CubicEase { EasingMode = EasingMode.EaseOut };
    private static readonly IEasingFunction EaseInOut = new CubicEase { EasingMode = EasingMode.EaseInOut };

    public static void ShowSmooth(UIElement element, double slideOffsetY = 6, int durationMs = 190)
    {
        if (element.Visibility == Visibility.Visible && element.Opacity >= 0.99)
            return;

        element.BeginAnimation(UIElement.OpacityProperty, null);

        var transform = EnsureTranslateTransform(element);
        transform.BeginAnimation(TranslateTransform.YProperty, null);

        element.Opacity = 0;
        transform.Y = slideOffsetY;
        element.Visibility = Visibility.Visible;

        var duration = TimeSpan.FromMilliseconds(durationMs);

        var fadeIn = new DoubleAnimation(0, 1, duration)
        {
            EasingFunction = EaseOut
        };

        var slideIn = new DoubleAnimation(slideOffsetY, 0, duration)
        {
            EasingFunction = EaseOut
        };

        element.BeginAnimation(UIElement.OpacityProperty, fadeIn);
        transform.BeginAnimation(TranslateTransform.YProperty, slideIn);
    }

    public static void HideImmediate(UIElement element)
    {
        element.BeginAnimation(UIElement.OpacityProperty, null);
        if (element.RenderTransform is TranslateTransform tt)
        {
            tt.BeginAnimation(TranslateTransform.YProperty, null);
            tt.Y = 0;
        }
        element.Opacity = 1;
        element.Visibility = Visibility.Collapsed;
    }

    public static void AnimateProgressValue(ProgressBar progressBar, double targetValue, int durationMs = 130)
    {
        var clamped = Math.Clamp(targetValue, progressBar.Minimum, progressBar.Maximum);
        var anim = new DoubleAnimation(clamped, TimeSpan.FromMilliseconds(durationMs))
        {
            EasingFunction = EaseInOut
        };
        progressBar.BeginAnimation(ProgressBar.ValueProperty, anim);
    }

    public static void ResetProgressValue(ProgressBar progressBar)
    {
        progressBar.BeginAnimation(ProgressBar.ValueProperty, null);
        progressBar.Value = 0;
    }

    private static TranslateTransform EnsureTranslateTransform(UIElement element)
    {
        if (element.RenderTransform is TranslateTransform existing && !existing.IsFrozen)
            return existing;

        var tt = new TranslateTransform();
        element.RenderTransform = tt;
        return tt;
    }
}
