# Aura Browser

Настольный веб-браузер на **WinUI 3 (Windows App SDK 1.7)** и **Microsoft Edge WebView2**, построенный по дизайн-системе **Aura Browser** (Material You + Windows 11 Acrylic/Mica).

## Возможности
- **Темы и материалы Windows 11**: Светлая / Тёмная / Системная тема, `Acrylic`, `Mica`, `Solid`, настройка акцентного цвета и радиуса скругления.
- **Пространства (Workspaces) и вкладки**: переключение расположения панели вкладок (`Сверху` / `Слева` / `Снизу`), поиск по открытым вкладкам, закрепление и усыпление неактивных вкладок.
- **Split View & Tiling**: режимы `Один`, `Сплит` (2 панели) и `2x2` (4 независимые панели).
- **Умный Omnibox**: выбор поисковика (DuckDuckGo, Google, Яндекс, Bing), подсказки из открытых вкладок, закладок и истории, панель разрешений сайта (`Camera`, `Mic`, `Location`, `Notifications`, `Cookies`) и быстрый зум.
- **Боковые панели**: Закладки, История, Загрузки (WebView2), Заметки с привязкой к URL, встроенный AI-ассистент.
- **Внутренние страницы**:
  - `aura://speeddial` — экспресс-панель для каждого Workspace.
  - `aura://settings` — настройки браузера, редактор панелей (`Toolbar Editor`), язык `RU` / `EN`, приватность (блокировщик трекеров, HTTPS-Only, DoH), автообновления.
  - `aura://extensions` — менеджер расширений Chrome MV3 (`Load unpacked`, `.crx`/`.zip`, прямая установка из Chrome Web Store / Edge Add-ons, закрепление на панели, popup-окна).
- **Автообновления**: проверка и установка новых версий через GitHub Releases (`C0dece/AuraBrowser`).

## Сборка и релиз
```powershell
.\scripts\build-release.ps1 -Version "1.0.0"
```
Для публикации новой версии достаточно создать и отправить тег `vX.Y.Z` — GitHub Actions (`.github/workflows/release.yml`) автоматически соберёт `AuraBrowser-vX.Y.Z-win-x64.zip` и опубликует GitHub Release.
