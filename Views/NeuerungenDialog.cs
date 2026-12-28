using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using OfficeInstall.Services;

namespace OfficeInstall.Views;

/// <summary>
/// Zeigt nach einem Update, was neu ist. Siehe <see cref="Neuerungen"/>.
/// Uebernommen vom COMPULAN Skript-Launcher.
/// </summary>
public static class NeuerungenDialog
{
    public static async Task Show(Window owner, string aktuell, string? vorher,
                                  IReadOnlyList<FassungsNeuerungen> fassungen)
    {
        var inhalt = new StackPanel { Spacing = 6, Margin = new Thickness(14, 10) };
        foreach (var fassung in fassungen)
        {
            // Bei nur einer Fassung steht ihre Nummer schon im Kopf.
            if (fassungen.Count > 1)
                inhalt.Children.Add(new TextBlock
                {
                    Text = $"Version {fassung.Fassung}  ({Datum(fassung.Datum)})",
                    FontSize = 14,
                    FontWeight = FontWeight.Bold,
                    Foreground = Farbe("TextBrush", "#CDD6F4"),
                    Margin = new Thickness(0, inhalt.Children.Count == 0 ? 0 : 14, 0, 0)
                });
            foreach (var zeile in fassung.Zeilen) inhalt.Children.Add(Zeile(zeile));
        }

        var dialog = new Window
        {
            Title = Loc.Tr($"Neu in Version {aktuell}", $"What's new in version {aktuell}"),
            Width = 620,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = Farbe("BaseBrush", "#1E1E2E")
        };

        var ok = new Button
        {
            Content = "OK",
            Width = 110,
            Height = 32,
            Margin = new Thickness(0, 14, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = Farbe("BlueBrush", "#89B4FA"),
            Foreground = Farbe("CrustBrush", "#11111B"),
            CornerRadius = new CornerRadius(5)
        };
        ok.Click += (_, _) => dialog.Close();
        dialog.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Enter or Key.Escape) dialog.Close();
        };

        dialog.Content = new StackPanel
        {
            Margin = new Thickness(20),
            Children =
            {
                new TextBlock
                {
                    Text = Loc.Tr("OfficeInstall wurde aktualisiert", "OfficeInstall has been updated"),
                    FontSize = 18,
                    FontWeight = FontWeight.Bold,
                    Foreground = Farbe("TextBrush", "#CDD6F4")
                },
                new TextBlock
                {
                    Text = string.IsNullOrEmpty(vorher)
                        ? Loc.Tr($"Das ist neu in Version {aktuell}:", $"This is new in version {aktuell}:")
                        : Loc.Tr($"Von {vorher} auf {aktuell}. Das ist neu:", $"From {vorher} to {aktuell}. This is new:"),
                    FontSize = 12,
                    Foreground = Farbe("SubtextBrush", "#A6ADC8"),
                    Margin = new Thickness(0, 2, 0, 12)
                },
                new Border
                {
                    Background = Farbe("CrustBrush", "#11111B"),
                    BorderBrush = Farbe("Surface1Brush", "#45475A"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Child = new ScrollViewer { MaxHeight = 380, Content = inhalt }
                },
                ok
            }
        };

        dialog.Opened += (_, _) => ok.Focus();
        await dialog.ShowDialog(owner);
    }

    private static Control Zeile(NeuerungsZeile zeile)
    {
        var text = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Foreground = zeile.IstUeberschrift ? Farbe("BlueBrush", "#89B4FA") : Farbe("TextBrush", "#CDD6F4")
        };
        text.Inlines!.AddRange(zeile.Stuecke.Select(s =>
        {
            var lauf = new Run(s.Text);
            if (s.Fett) lauf.FontWeight = FontWeight.Bold;
            if (s.Kursiv) lauf.FontStyle = FontStyle.Italic;
            if (s.Code) lauf.FontFamily = new FontFamily("Consolas,Cascadia Mono,monospace");
            return lauf;
        }));

        if (zeile.IstUeberschrift)
        {
            text.FontSize = 13;
            text.Margin = new Thickness(0, 6, 0, 0);
            return text;
        }

        var punkt = new TextBlock
        {
            Text = zeile.Eingerueckt ? "–" : "•",
            FontSize = 12,
            Foreground = Farbe("SubtextBrush", "#A6ADC8"),
            Width = 14
        };
        Grid.SetColumn(text, 1);
        return new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            Margin = new Thickness(zeile.Eingerueckt ? 16 : 0, 0, 0, 0),
            Children = { punkt, text }
        };
    }

    /// <summary>Farbe aus App.axaml - folgt Hell und Dunkel -, sonst die angegebene.</summary>
    private static IBrush Farbe(string schluessel, string ersatz)
    {
        var app = Application.Current;
        if (app is not null && app.TryGetResource(schluessel, app.ActualThemeVariant, out var wert) && wert is IBrush pinsel)
            return pinsel;
        return new SolidColorBrush(Color.Parse(ersatz));
    }

    /// <summary>"2026-12-28" als "28.12.2026" - oder so, wie es dasteht.</summary>
    private static string Datum(string roh)
        => DateTime.TryParseExact(roh, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tag)
            ? tag.ToString(Loc.Tr("dd.MM.yyyy", "yyyy-MM-dd"), CultureInfo.InvariantCulture)
            : roh;
}
