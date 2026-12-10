# HANDOFF — Aura Browser

## Текущее состояние
- **Этап 1–6 выполнены**:
  - Стек: `.NET 8` (`net8.0-windows10.0.19041.0`), `Microsoft.WindowsAppSDK 1.7.260224002`, встроенный WebView2 SDK (`AreBrowserExtensionsEnabled`, `AddBrowserExtensionAsync`), `WindowsPackageType=None`, `WindowsAppSDKSelfContained=true`.
  - Оболочка: `MainWindow.xaml` (+ `MainWindow.xaml.cs`, `MainWindow.TabsAndWebView.cs`, `MainWindow.PanelsAndOverlays.cs`) по макетам Stitch (`Design/aura_browser_design_system.md`), поддержка Light/Dark/System и Acrylic/Mica/Solid, вкладки Top/Left/Bottom, Workspaces, Tab Search, Split View (`Single`/`Split`/`2x2`), Omnibox с поисковиком и автодополнением, Site Permissions Popover, Bookmarks Bar, Sidebar Drawer (Bookmarks, History, Downloads, Notes, AI Assistant), Find in Page (`Ctrl+F`), Quick Commands (`Ctrl+Shift+P`), Screenshot (`CapturePreviewAsync`), AdBlocker, HTTPS-Only, Mouse Gestures.
  - Внутренние страницы: `Views/SpeedDialView.xaml(.cs)`, `Views/SettingsView.xaml(.cs)` (включая Toolbar Editor, RU/EN локализацию и обновления GitHub Releases), `Views/ExtensionsView.xaml(.cs)` (MV3 unpacked, `.crx`/`.zip`, Chrome Web Store / Edge Add-ons).
  - Автоматизация: `scripts/build-release.ps1` и `.github/workflows/release.yml`.
  - GitHub: `https://github.com/C0dece/AuraBrowser`.

## Проверка
- Visual QA выполнен на реальном окне `AuraBrowser.exe` в Dark и Light темах (`SpeedDial`, `Settings`, `Extensions` в режиме `Split`).
- Проверена загрузка CRX3 из Chrome Web Store (`200 OK`) с параметрами `prod=chromecrx`.
- Сборка релиза через `scripts/build-release.ps1` и публикация в GitHub Releases `v1.0.0`.
