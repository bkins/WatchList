using Serilog;
using Microsoft.Maui.Controls;
using WatchLists.Services;

namespace WatchLists
{
    public partial class App : Application
    {
        public IServiceProvider Services { get; }
        private readonly SyncService _syncService;

        public App (IServiceProvider services, SyncService syncService)
        {
            InitializeComponent();
            Services     = services;
            _syncService = syncService;
            UserAppTheme = AppTheme.Dark;
        }

        // Add a static property for convenience
        public new static App Current => Application.Current as App
            ?? throw new InvalidOperationException("WatchList has not been initialized.");

        protected override Window CreateWindow(IActivationState? activationState) => new(new AppShell());

        protected override async void OnStart()
        {
            base.OnStart();
            await TriggerAutoImportAsync();
        }

        protected override async void OnResume()
        {
            base.OnResume();
            await TriggerAutoImportAsync();
        }

        protected override void OnSleep()
        {
            TriggerAutoExport();
            Log.CloseAndFlush();
            base.OnSleep();
        }

        private async Task TriggerAutoImportAsync()
        {
            try
            {
                var settings = Services.GetService<Services.SettingsService>();
                if (settings != null && settings.GetAutoSyncEnabled())
                {
                    await _syncService.SyncAutomaticallyAsync();
                }
            }
            catch (Exception ex)
            {
                _ = Logger.FileLogger.WriteLogAsync($"App TriggerAutoImportAsync error: {ex.Message}");
            }
        }

        private void TriggerAutoExport()
        {
            try
            {
                var settings = Services.GetService<Services.SettingsService>();
                if (settings != null && settings.GetAutoSyncEnabled())
                {
                    _ = Task.Run(_syncService.SyncAutomaticallyAsync);
                }
            }
            catch (Exception ex)
            {
                _ = Logger.FileLogger.WriteLogAsync($"App TriggerAutoExport error: {ex.Message}");
            }
        }
    }
}
