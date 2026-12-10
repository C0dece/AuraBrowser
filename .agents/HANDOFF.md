# Aura Browser — Handoff

## Текущий релиз и статус
- **Версия**: `v1.0.3` (`AuraBrowser.exe`, `.NET 8`, `WindowsAppSDK 1.7.260224002`, unpackaged x64 self-contained).
- **Репозиторий**: `https://github.com/C0dece/AuraBrowser` (`main`).

## Что сделано в v1.0.3
- **Прозрачность, тонировка, размытие и подложки иконок**:
  - Настоящая прозрачность окна и панелей (`PanelOpacityPercent` 0..100%, `BlurTintPercent` 0..100%, `BlurIntensityPercent` 0..100%, `GlassTintColorHex`, `TransparentOmnibox`).
  - Стиль `AuraIconBtnStyle` убирает серые прямоугольные подложки на кнопках-иконках (в т.ч. в disabled-состоянии), добавлена настройка фона и прозрачности иконок (`IconTileBackgroundHex`, `IconTileOpacityPercent`, 0% по умолчанию).
- **Скругление углов по зонам**:
  - Отдельная карточка с радиусом 0–20px и независимыми переключателями `RoundTabs`, `RoundOmnibox`, `RoundButtons`, `ApplyCornerRadiusToViewport`, `RoundPopupsAndCards`.
- **Омнибокс, вкладки и пространства**:
  - Концентрические отступы в `OmniboxBorder` вокруг иконки поисковой системы; чёткие границы вкладок (`UseLayoutRounding`, ровный `Padding`); гармонизированное меню «Пространства».
- **ПКМ-меню и Drag & Drop**:
  - Убрано наложение `AppTitleBarDragArea` из-под вкладок + настроены `InputNonClientPointerSource` `Passthrough` области — ПКМ по табу открывает контекстное меню вкладки вместо системного окна Windows.
  - Индивидуальные контекстные меню для каждой панели (вкладки, адресная, закладки, боковая, статус) только с её собственными настройками.
  - Вкладки и закладки переведены с внутренних `Button` на `Border` (`CanDrag=True`, `AllowDrop=True`), поддерживают переупорядочивание и перетаскивание в `DragDropOverlay` (в том числе перенос существующей вкладки в Split через `OpenExistingTabInSplitPane`).
