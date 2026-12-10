# HANDOFF — Aura Browser

## Текущее состояние
- **Релиз v1.0.1 (все исправления по итогам живого E2E и Visual QA)**:
  - Инициализация профиля WebView2 при старте через фоновый `CoreWebView2Controller` (`IsVisible = false`), без блокировки UI Automation и без ошибки при установке расширений до открытия веб-сайта.
  - Фильтрация системных компонентов Edge (`Microsoft Clipboard Extension`, `Microsoft Edge PDF Viewer`) из списка расширений; рабочий пресет `JSON Viewer Pro` (`eifflpmocdbdmepbjaopkkhbfmdgijcc`); увеличение высоты карточек расширений (`ItemHeight="208"`) для исключения клиппинга; автозакрытие `ExtensionPopupOverlay` при смене вкладок и повторном клике.
  - Адаптивная вёрстка `SettingsView` (`HorizontalScrollBarVisibility="Disabled"`, `ColumnDefinition Width="*" MaxWidth="760"`) для узких окон, Split View и левых вкладок; кнопка очистки кэша/cookies WebView2.
  - Реальные favicon сайтов (`CoreWebView2.FaviconChanged`), индикатор загрузки (`ProgressBar`), локальный стек `Назад`/`Вперёд` между `aura://` и веб-сайтами, средняя кнопка мыши на вкладках, Mute/CloseOthers/AddToSpeedDial, поиск в закладках и истории, улучшенный дизайн AI-чата, исправление `OmniboxPopup` и стрелок `Up`/`Down`, подсказки `ToolTip` на всех кнопках.
- Репозиторий: `https://github.com/C0dece/AuraBrowser` (теги `v1.0.0`, `v1.0.1`).

## Проверка
- E2E UIA-тест на живом окне `AuraBrowser.exe`: загрузка `https://github.com/` с favicon, установка `Dark Reader` из Chrome Web Store, закрепление и открытие popup, сохранение расширения после перезапуска, проверка обновлений через GitHub Releases API, переключение темы и `Left` вкладок, 0 ошибок в Event Log.
- Сборка `scripts/build-release.ps1 -Version "1.0.1"` и публикация GitHub Release `v1.0.1`.
