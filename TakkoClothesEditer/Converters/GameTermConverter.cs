using System;
using System.Globalization;
using System.Windows.Data;
using TakkoClothesEditer.Constants;

namespace TakkoClothesEditer.Converters;

/// <summary>
/// Displays a raw game identifier as "Friendly Name (raw)".
/// </summary>
/// <remarks>
/// Display only. The bound item is left untouched, so a combo box's SelectedItem is still the raw
/// identifier - which matters because those values are parsed back through <c>Enum.Parse</c> and
/// matched against file names. Identifiers the table does not describe, such as audio names, pass
/// straight through.
/// </remarks>
public class GameTermLabelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return GameTerms.GetLabel(value as string);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotSupportedException($"{nameof(GameTermLabelConverter)} is display-only.");
    }
}

/// <summary>
/// Supplies the one-line explanation for a raw game identifier, for use as a tooltip.
/// </summary>
public class GameTermDescriptionConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var description = GameTerms.GetDescription(value as string);

        // Returning null rather than an empty string suppresses the tooltip entirely, instead of
        // showing an empty box on hover.
        return string.IsNullOrEmpty(description) ? null : description;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotSupportedException($"{nameof(GameTermDescriptionConverter)} is display-only.");
    }
}
