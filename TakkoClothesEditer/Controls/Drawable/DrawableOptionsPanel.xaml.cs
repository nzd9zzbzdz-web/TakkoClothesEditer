using System;
using System.Windows;
using System.Windows.Controls;
using TakkoClothesEditer.Models.Drawable;

namespace TakkoClothesEditer.Controls;

/// <summary>
/// The per-drawable options panel: audio, flags, skin, hair scale, high heels and preview
/// settings.
/// </summary>
/// <remarks>
/// <para>
/// This markup previously existed twice in SelectedDrawable.xaml - once for the single selection
/// and once for a multi-selection - and the two copies were character-for-character identical
/// apart from the binding root and a handful of x:Name suffixes. Every new property had to be
/// added in both places, and the two had already begun to be maintained independently.
/// </para>
/// <para>
/// The panel takes the drawable to edit as a dependency property, so the host decides whether
/// that is <c>SelectedDrawable</c> or <c>FirstDrawable</c>, and forwards child change
/// notifications back out unchanged.
/// </para>
/// </remarks>
public partial class DrawableOptionsPanel : UserControl
{
    public static readonly DependencyProperty DrawableProperty =
        DependencyProperty.Register(
            nameof(Drawable),
            typeof(GDrawable),
            typeof(DrawableOptionsPanel),
            new PropertyMetadata(null));

    public static readonly DependencyProperty IsPreviewEnabledProperty =
        DependencyProperty.Register(
            nameof(IsPreviewEnabled),
            typeof(bool),
            typeof(DrawableOptionsPanel),
            new PropertyMetadata(false));

    /// <summary>
    /// Raised when any field in the panel is changed by the user.
    /// </summary>
    /// <remarks>
    /// The ORIGINAL sender is forwarded deliberately. The host's handler identifies which property
    /// changed by reading <c>Tag</c> off the sender and applying it by reflection, so substituting
    /// this panel as the sender would break every field silently rather than loudly.
    /// </remarks>
    public event EventHandler<UpdatedEventArgs> IsUpdated;

    /// <summary>The drawable being edited.</summary>
    public GDrawable Drawable
    {
        get => (GDrawable)GetValue(DrawableProperty);
        set => SetValue(DrawableProperty, value);
    }

    /// <summary>
    /// Whether the 3D preview is running. Lives on the AddonManager rather than the drawable,
    /// so it is passed in separately.
    /// </summary>
    public bool IsPreviewEnabled
    {
        get => (bool)GetValue(IsPreviewEnabledProperty);
        set => SetValue(IsPreviewEnabledProperty, value);
    }

    public DrawableOptionsPanel()
    {
        InitializeComponent();
    }

    private void OnChildUpdated(object sender, UpdatedEventArgs e)
    {
        IsUpdated?.Invoke(sender, e);
    }
}
