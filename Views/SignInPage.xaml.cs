using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using nutri.Services;
using Windows.System;

namespace nutri.Views;

public sealed partial class SignInPage : Page
{
    public SignInPage()
    {
        InitializeComponent();
        EmailBox.Text = Session.Local.Email ?? "";
        ServerCaption.Text = $"Signing in to {Session.Server.Authority}";
        Loaded += (_, _) =>
        {
            if (string.IsNullOrEmpty(EmailBox.Text)) EmailBox.Focus(FocusState.Programmatic);
            else PasswordBox.Focus(FocusState.Programmatic);
        };
    }

    private void Field_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        e.Handled = true;
        SignIn_Click(sender, new RoutedEventArgs());
    }

    private async void SignIn_Click(object sender, RoutedEventArgs e)
    {
        if (Busy.IsActive) return;
        ErrorBar.IsOpen = false;

        var server = Session.Server;
        if (string.IsNullOrWhiteSpace(EmailBox.Text) || string.IsNullOrEmpty(PasswordBox.Password))
        {
            ShowError("Enter your email and password.");
            return;
        }

        SetBusy(true);
        try
        {
            await Session.SignInAsync(server, EmailBox.Text.Trim(), PasswordBox.Password);
        }
        catch (NutriApiException ex)
        {
            PasswordBox.Password = "";
            ShowError(ex.Code == "not_found"
                ? $"{Session.Server.Authority} doesn't support nutri for Windows yet. Try again after the server is updated."
                : ex.Message);
            SetBusy(false);
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        Busy.IsActive = busy;
        SignInText.Opacity = busy ? 0 : 1;
        EmailBox.IsEnabled = PasswordBox.IsEnabled = !busy;
    }

    private void ShowError(string message)
    {
        ErrorBar.Title = "Couldn't sign in";
        ErrorBar.Message = message;
        ErrorBar.IsOpen = true;
    }
}
