# Aura Browser (WebView2_WinUI3)

Настольный браузер на базе **WinUI 3 (Windows App SDK)** и **Microsoft Edge WebView2** с оболочкой в стиле **Aura Browser Design System** (Material You + Windows 11 Acrylic/Mica).

## Стек и сборка
- Платформа: `.NET 8` (`net8.0-windows10.0.19041.0`), `WinUI 3`, `Microsoft.WindowsAppSDK 1.7.260224002`, `Microsoft.Web.WebView2 1.0.3967.48`.
- Режим поставки: unpackaged (`WindowsPackageType=None`) + `WindowsAppSDKSelfContained=true`.
- Сборка из CLI:
  ```powershell
  & "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe" .\WebView2_WinUI3_Sample\WebView2_WinUI3_Sample.csproj /t:Restore,Build /p:Configuration=Release /p:Platform=x64 /v:minimal
  ```
- Репозиторий обновлений и кода: `https://github.com/C0dece/AuraBrowser`.

## Структура
- `Design/` — исходные Stitch HTML/CSS-макеты и `aura_browser_design_system.md` (референс дизайна).
- `WebView2_WinUI3_Sample/` — основной проект приложения:
  - `Models/` — модели настроек, вкладок, пространств (Workspaces), закладок, истории, загрузок, заметок, расширений, Speed Dial.
  - `Services/` — персистентность (`%LocalAppData%\AuraBrowser`), локализация (`RU`/`EN`), темы (`Light`/`Dark`/`System`, `Acrylic`/`Mica`/`Solid`), менеджер расширений WebView2 (unpacked, `.zip`, `.crx`, Chrome Web Store), блокировщик рекламы/трекеров, AI-ассистент, модуль автообновлений GitHub Releases.
  - `Views/` — внутренние страницы (`aura://speeddial`, `aura://settings`, `aura://extensions`, боковые панели и поповеры).
  - `MainWindow.xaml(.cs)` — главное окно браузера (Titlebar + TabStrip, Omnibox, Bookmarks Bar, Left Sidebar Rail + Drawer, Split/Tiling Content Host, Status Bar).
- `.github/workflows/` и `scripts/` — автоматизация сборки и GitHub Releases.

## Правила проекта
- Все настройки пользователя и профиль WebView2 хранятся в `%LocalAppData%\AuraBrowser\`.
- Не хардкодить локальные секреты/токены в репозиторий.
- После изменений в UI обязательно проверять сборку и визуальное состояние окна в Light и Dark темах.
