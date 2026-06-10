using System.Windows;
using RdpManager.Views;

namespace RdpManager.Services;

public static class ErrorDialogService
{
    public static void Show(Window owner, string title, string message, Exception exception)
    {
        AppLogService.Error(exception, message);
        ErrorDialogWindow dialog = new(title, message, exception.ToString())
        {
            Owner = owner
        };
        dialog.ShowDialog();
    }

    public static void Show(Window owner, string title, string message, string details)
    {
        AppLogService.Info($"{title}: {message} {details}");
        ErrorDialogWindow dialog = new(title, message, details)
        {
            Owner = owner
        };
        dialog.ShowDialog();
    }
}
