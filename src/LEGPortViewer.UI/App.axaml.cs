// SPDX-License-Identifier: Apache-2.0
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using LEGPortViewer.Core.Scanning;
using LEGPortViewer.Core.Services;
using LEGPortViewer.UI.Services;
using LEGPortViewer.UI.ViewModels;
using LEGPortViewer.UI.Views;

namespace LEGPortViewer.UI;

public partial class App : Application
{
    private MainWindow? _window;
    private MainWindowViewModel? _viewModel;
    private DialogService? _dialogs;
    private TrayIcon? _tray;
    private NativeMenuItem? _openItem;
    private NativeMenuItem? _pauseItem;
    private NativeMenuItem? _freeItem;
    private NativeMenuItem? _aboutItem;
    private NativeMenuItem? _exitItem;
    private IClassicDesktopStyleApplicationLifetime? _desktop;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _desktop = desktop;
            var monitor = new PortMonitor(PortScannerFactory.Create(), TimeSpan.FromSeconds(2));
            _window = new MainWindow();
            _dialogs = new DialogService(_window);
            _viewModel = new MainWindowViewModel(monitor, _dialogs);
            _window.DataContext = _viewModel;

            BuildTray();
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            desktop.Exit += OnExit;
            monitor.Start();

            bool startHidden = !(desktop.Args?.Contains("--show") ?? false);
            if (startHidden)
            {
                _viewModel.OnWindowHidden();
            }
            else
            {
                desktop.MainWindow = _window;
                _viewModel.OnWindowShown();
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void BuildTray()
    {
        _openItem = new NativeMenuItem("Open LEGPortViewer");
        _pauseItem = new NativeMenuItem(_viewModel!.PauseMenuText);
        _freeItem = new NativeMenuItem("Free Memory Now");
        _aboutItem = new NativeMenuItem("About & Licenses");
        _exitItem = new NativeMenuItem("Exit");
        _openItem.Click += OnOpenClick;
        _pauseItem.Click += OnPauseClick;
        _freeItem.Click += OnFreeClick;
        _aboutItem.Click += OnAboutClick;
        _exitItem.Click += OnExitClick;

        var menu = new NativeMenu
        {
            _openItem,
            new NativeMenuItemSeparator(),
            _pauseItem,
            _freeItem,
            _aboutItem,
            new NativeMenuItemSeparator(),
            _exitItem,
        };

        _tray = new TrayIcon
        {
            Icon = CreateTrayIcon(),
            ToolTipText = "LEGPortViewer",
            Menu = menu,
            IsVisible = true,
        };
        _tray.Clicked += OnTrayClicked;
        TrayIcon.SetIcons(this, new TrayIcons { _tray });
    }

    /// <summary>Rasterizes the XAML vector icon once; the bitmap is released after the platform copies it.</summary>
    private WindowIcon CreateTrayIcon()
    {
        var drawing = (IImage)this.FindResource("BrandIcon")!;
        var image = new Avalonia.Controls.Image { Source = drawing, Width = 64, Height = 64 };
        image.Measure(new Size(64, 64));
        image.Arrange(new Rect(0, 0, 64, 64));
        using var bitmap = new RenderTargetBitmap(new PixelSize(64, 64));
        bitmap.Render(image);
        return new WindowIcon(bitmap);
    }

    private void OnTrayClicked(object? sender, EventArgs e) => _window?.ShowFromTray();

    private void OnOpenClick(object? sender, EventArgs e) => _window?.ShowFromTray();

    private void OnPauseClick(object? sender, EventArgs e) => _viewModel?.TogglePauseCommand.Execute(null);

    private void OnFreeClick(object? sender, EventArgs e) => _viewModel?.FreeMemoryCommand.Execute(null);

    private void OnAboutClick(object? sender, EventArgs e) => _dialogs?.ShowAbout();

    private void OnExitClick(object? sender, EventArgs e)
    {
        if (_window is not null)
        {
            _window.AllowClose = true;
        }

        _desktop?.Shutdown();
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.PauseMenuText) && _pauseItem is not null && _viewModel is not null)
        {
            _pauseItem.Header = _viewModel.PauseMenuText;
        }
    }

    private void OnExit(object? sender, ControlledApplicationLifetimeExitEventArgs e)
    {
        if (_desktop is not null)
        {
            _desktop.Exit -= OnExit;
        }

        if (_viewModel is not null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        if (_openItem is not null) _openItem.Click -= OnOpenClick;
        if (_pauseItem is not null) _pauseItem.Click -= OnPauseClick;
        if (_freeItem is not null) _freeItem.Click -= OnFreeClick;
        if (_aboutItem is not null) _aboutItem.Click -= OnAboutClick;
        if (_exitItem is not null) _exitItem.Click -= OnExitClick;

        if (_tray is not null)
        {
            _tray.Clicked -= OnTrayClicked;
            _tray.IsVisible = false;
            _tray.Dispose();
            _tray = null;
        }

        _dialogs?.CloseAll();
        _viewModel?.Dispose();
        _viewModel = null;
        _window = null;
    }
}
