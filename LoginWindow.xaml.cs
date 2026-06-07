using Microsoft.Web.WebView2.Core;
using System;
using System.Threading.Tasks;
using System.Windows;

namespace UserPermissionSummaryApp
{
    public partial class LoginWindow : Window
    {
        private readonly string _startUrl;

        public string? Sid { get; private set; }

        public LoginWindow(string startUrl)
        {
            InitializeComponent();
            _startUrl = startUrl;
            Loaded += LoginWindow_Loaded;
        }

        private async void LoginWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                await WebView.EnsureCoreWebView2Async();
                WebView.CoreWebView2.NavigationCompleted += CoreWebView2_NavigationCompleted;
                WebView.Source = new Uri(_startUrl);
            }
            catch (Exception ex)
            {
                MessageBox.Show("WebView2 initialization failed: " + ex.Message);
                DialogResult = false;
                Close();
            }
        }

        private async void CoreWebView2_NavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            try
            {
                var uri = WebView.Source?.ToString() ?? _startUrl;
                var cookies = await WebView.CoreWebView2.CookieManager.GetCookiesAsync(uri);
                foreach (var c in cookies)
                {
                    if (string.Equals(c.Name, "sid", StringComparison.OrdinalIgnoreCase))
                    {
                        Sid = c.Value;
                        DialogResult = true;
                        Close();
                        return;
                    }
                }
            }
            catch { }
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
