using System.Windows;
using System.Windows.Navigation;
using CommunityToolkit.Mvvm.DependencyInjection;
using Flow.Launcher.SettingPages.ViewModels;
using Flow.Launcher.ViewModel;

namespace Flow.Launcher.SettingPages.Views;

public partial class SettingsPaneProxy
{
    private SettingsPaneProxyViewModel _viewModel = null!;
    private readonly SettingWindowViewModel _settingViewModel = Ioc.Default.GetRequiredService<SettingWindowViewModel>();

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        // Sometimes the navigation is not triggered by button click,
        // so we need to reset the page type
        _settingViewModel.PageType = typeof(SettingsPaneProxy);

        // If the navigation is not triggered by button click, view model will be null again
        if (_viewModel == null)
        {
            _viewModel = Ioc.Default.GetRequiredService<SettingsPaneProxyViewModel>();
            DataContext = _viewModel;
        }
        if (!IsInitialized)
        {
            InitializeComponent();
        }

        // PasswordBox.Password is not bindable, so keep it in sync manually.
        ProxyPasswordBox.Password = _viewModel.Settings.Proxy.Password ?? string.Empty;

        base.OnNavigatedTo(e);
    }

    private void ProxyPasswordBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (_viewModel == null)
            return;

        _viewModel.Settings.Proxy.Password = ProxyPasswordBox.Password;
    }
}
