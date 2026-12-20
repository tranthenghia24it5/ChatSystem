using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace ChatSystem.Client.Helpers;

public static class TextHighlightBehavior
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text", typeof(string), typeof(TextHighlightBehavior),
        new PropertyMetadata(string.Empty, OnTextChanged));

    public static readonly DependencyProperty HighlightProperty = DependencyProperty.RegisterAttached(
        "Highlight", typeof(string), typeof(TextHighlightBehavior),
        new PropertyMetadata(string.Empty, OnTextChanged));

    public static string GetText(DependencyObject element) => (string)element.GetValue(TextProperty);
    public static void SetText(DependencyObject element, string value) => element.SetValue(TextProperty, value);

    public static string GetHighlight(DependencyObject element) => (string)element.GetValue(HighlightProperty);
    public static void SetHighlight(DependencyObject element, string value) => element.SetValue(HighlightProperty, value);

    private static void OnTextChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not TextBlock textBlock) return;

        string text = GetText(textBlock) ?? "";
        string keyword = GetHighlight(textBlock) ?? "";
        textBlock.Inlines.Clear();

        if (text.Length == 0) return;
        if (keyword.Length == 0)
        {
            textBlock.Inlines.Add(new Run(text));
            return;
        }

        int cursor = 0;
        while (cursor < text.Length)
        {
            int match = text.IndexOf(keyword, cursor, StringComparison.CurrentCultureIgnoreCase);
            if (match < 0) break;
            if (match > cursor)
                textBlock.Inlines.Add(new Run(text.Substring(cursor, match - cursor)));

            textBlock.Inlines.Add(new Run(text.Substring(match, keyword.Length))
            {
                Background = Brushes.Yellow,
                Foreground = Brushes.Black,
                FontWeight = FontWeights.Bold
            });
            cursor = match + keyword.Length;
        }

        if (cursor < text.Length)
            textBlock.Inlines.Add(new Run(text[cursor..]));
        if (textBlock.Inlines.Count == 0)
            textBlock.Inlines.Add(new Run(text));
    }
}
