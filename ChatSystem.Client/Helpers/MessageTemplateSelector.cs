using System.Windows;
using System.Windows.Controls;
using ChatSystem.Client.Models;

namespace ChatSystem.Client.Helpers;

/// <summary>
/// Chon bong bong GUI (phai, xanh) hoac NHAN (trai, xam) theo MessageModel.IsMe;
/// dong nhat ky cuoc goi duoc ve o giua khung chat.
/// </summary>
public sealed class MessageTemplateSelector : DataTemplateSelector
{
    public DataTemplate? SentTemplate { get; set; }
    public DataTemplate? ReceivedTemplate { get; set; }
    public DataTemplate? CallLogTemplate { get; set; }

    public override DataTemplate? SelectTemplate(object? item, DependencyObject container)
    {
        if (item is MessageModel { IsCallLog: true } && CallLogTemplate != null) return CallLogTemplate;
        return item is MessageModel { IsMe: true } ? SentTemplate : ReceivedTemplate;
    }
}
