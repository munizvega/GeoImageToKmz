using System.Globalization;

using Avalonia.Controls;
using Avalonia.Layout;

using GeoImageToKmzMapEditor.Resources;

namespace GeoImageToKmzMapEditor.Views;

internal static class KmzOutputOverwriteDialog
{
    public static async Task<bool> ShowAsync(Window owner, string outputPath)
    {
        Window dialog = new()
        {
            Title = Strings.KmzExportOverwriteTitle,
            Width = 480,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        StackPanel panel = new() { Margin = new Avalonia.Thickness(20), Spacing = 16 };
        panel.Children.Add(new TextBlock
        {
            Text = string.Format(CultureInfo.CurrentCulture, Strings.KmzExportOverwriteConfirmation, outputPath),
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        });

        StackPanel buttons = new()
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10
        };
        Button cancel = new() { Content = Strings.ButtonCancel, MinWidth = 80, IsCancel = true };
        Button accept = new() { Content = Strings.ButtonAccept, MinWidth = 80 };
        cancel.Click += (_, _) => dialog.Close(false);
        accept.Click += (_, _) => dialog.Close(true);
        buttons.Children.Add(cancel);
        buttons.Children.Add(accept);
        panel.Children.Add(buttons);
        dialog.Content = panel;

        return await dialog.ShowDialog<bool>(owner);
    }
}