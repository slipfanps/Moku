**Moku settings review**

I checked all 28 renders (y-values from the `_full` shots). Today the card (#181819) is only 13 levels lighter than the content (#0B0B0C), and the switches are 48×28 with a white track.

## 1. Overlaps and broken layout
- **Title to first card is 5 px** on Общие, Панель задач, Звонки and Внешний вид (glyphs end at y=41, card starts at 47). The descenders of д and щ touch the card. Title to section header is 35 px elsewhere.
- **Four left edges:** footers and the Keys intro at the card edge (x=322), titles and headers at 327, row text at 339, Игры rules text at 341.
- **Footers glued to cards:**
  - "Пипетка цвета…" (Инструменты): 4 px under its card.
  - "Шесть слотов…" (Вкладки): 5 px below one card, 4 px above the next.
  - "Напоминания" and "Цены" intros (Виджеты): 6 px above their cards.
  - Normal footer gap elsewhere: 14–16 px.
- **Separators drawn on half-pixels:**
  - Вкладки slots: separators 2/3 and 3/4 are invisible; 4/5 and 5/6 are blurred over two rows.
  - Missing separators: before "Музыка из" (Остров) and in the Виджеты weather and city cards.
- **Group gaps:** 30 px normally, 54 px before "PC Deck", 12 px before the Инструменты code block.
- **Segmented controls wrap:** "Поверхность" (11 options) runs to 2 lines, and "Сердца" sits alone on line 2.
- **Controls jump columns:** segmented controls sit right on Форма but under the text on Анимация, Позиция and Формат времени. Sliders are a 182 px track with the value ("100%", "150 ms") floating mid-row.
- **Text fields** are 175–320 px wide at random, each with a disabled "Сохранить" (22 on Горячие клавиши).
- **Truncated text:** the sidebar label "Специальные возмож…" and the preview caption "…переклю…".
- **Misleading switch:** the disabled ON switch (ИИ-агенты) looks like an enabled OFF switch.
- **Горячие клавиши:** each row is 92 px, so the page is 2,080 px. The intro sits 8 px under the title.
- **ИИ-агенты:** buttons sit at x=658 vs 689, and Hermes's button wraps to its own line.
- **Виджеты:** a ~60 px blank before "Фаренгейт", a 260 px colour-wheel row, and "Убрать все…" floating outside any card.
- **Long warning:** the glass-capture warning is 3 lines in primary white, with the switch centred on 5 lines.
- **Инструменты:** the curl examples wrap mid-URL.
- **Стриминг:** dark swatches vanish on the card (no outline).
- **Untranslated strings:** English ("Left side", surface names, "Place…", agent descriptions) and German day initials "M D M D F S S".

## 2. Target spec
**Typeface: bundle Inter 4 as static weights** (400/500/600/700), plus Inter Display for 20 px and up.
- Inter is the closest free match to SF Pro, has full Cyrillic, and supports tabular figures.
- Not Segoe UI Variable (reads as Windows; WPF can't use its optical-size axis) and not Geist (wide Cyrillic).
- Geist Mono only in code blocks; no Quicksand anywhere in settings.
- Set `LineStackingStrategy=BlockLineHeight`.

| Role | Size/line height (px) | Weight |
|---|---|---|
| Toolbar page title | 15/20 | SemiBold |
| Hero title (About, previews) | 22/28 | Bold (Inter Display) |
| Group header | 13/18 | SemiBold |
| Row label | 14/20 | Regular (not Medium) |
| Row subtitle | 12/16 | Regular, secondary |
| Control text | 13/18 | Regular (selected segment Medium) |
| Footer, caption, value | 12/16 | Regular, tabular |
| Sidebar | 14/20 | Regular |
| Code | 12/18 Geist Mono | Regular |

**Layout** (4-pt grid):
- Window 880×700; sidebar 240; content column max 600 with 20 px margins.
- Card: radius 10, 1 px border, 12 px horizontal padding.
- Rows: 8 px vertical padding; min height 40 (one line) or 54 (with subtitle).
- Row grid: [text * | 16 | control]. Controls right-aligned and vertically centred.
- Separators: 1 px, inset 12 on both sides, `UseLayoutRounding=True`.
- Gaps: header→card 6, card→footer 6, →next header 20, card→card 20.
- Headers and footers align with row text. Subtitles max 2 lines; longer text goes into an (i) popover.

**Sidebar:**
- Full height on Mica; no title bar.
- Search field 28 px tall, radius 7.
- Items 32 px tall, radius 6. Selected item: accent fill with white text.
- Groups separated by 12 px.
- Icons: Sequoia-style 20×20 coloured tiles (radius 5, white glyph):

  | Item | Tile |
  |---|---|
  | Общие | #8E8E93 |
  | Доступ | #0A84FF |
  | Остров | #5E5CE6 |
  | Вкладки | #FF9F0A |
  | Виджеты | #32ADE6 |
  | Звонки | #30D158 |
  | Стриминг | #BF5AF2 |
  | Игры | #FF453A |
  | ИИ | #FF375F |
  | Инструменты | #AC8E68 |

- Rename the page to "Универсальный доступ".

**Toolbar:** 52 px tall with the page title; it turns solid with a 1 px hairline on scroll. The version moves to About.

**Dark colours:**

| Token | Value |
|---|---|
| Content | #1E1E1E |
| Sidebar | Mica Alt, fallback #262626 |
| Card | #2A2A2A, border #FFFFFF0F |
| Separator | #FFFFFF14 |
| Text | primary #FFFFFFD9, secondary #FFFFFF8C, tertiary #FFFFFF40 |
| Accent | #0A84FF (hover #409CFF); focus ring 3 px #0A84FF80 |
| Control fill | #FFFFFF1F |
| Field | background #1C1C1C, border #FFFFFF1F |
| Status | green #30D158, red #FF453A |

**Controls** (26 px tall unless noted):
- **Switch:** 32×18, 14 px white thumb. Off track #FFFFFF26, on accent, 150 ms transition.
- **Segmented:** track #FFFFFF14, radius 6. Selected thumb inset 2, #FFFFFF38 with shadow. At most 4 equal segments, never wraps; 5 or more options becomes a pop-up.
- **Pop-up:** hugs its content (96–220), ⌃⌄ glyph, right-aligned.
- **Push button:** hugs its content, 12 px padding. Default button accent; destructive button red text.
- **Slider:** 200 px in the control column. 4 px rail, 16 px knob. Value in a 40 px tabular column to its right. Tick marks when the values are stepped.
- **Text field:** radius 6. Commits on Enter or blur. Widths 200 or 280 only. Errors in red below.
- **Number:** a 56 px field plus a stepper.
- **Swatches:**
  - 20 px circles, 8 px gap, 1 px #FFFFFF26 inner ring.
  - Selected swatch: a white centre dot.
  - The last swatch, "Другой…", opens a popover with the wheel and a hex field.
- **Drill-in row:** value plus a ›; the whole row highlights on hover (#FFFFFF0A).
- **Help:** a 16 px (i) opens a 280 px popover.
- **Disabled:** tertiary text, controls at 40% opacity. Dependent rows stay visible.
- **Status:** a 6 px dot plus text, no pill.

## 3. Widgets and custom pickers
**Widgets gallery**
- Today: live data leaves many tiles reading "Получаю курсы…" or truncated. Selection is a heavy white outline, and about 3,500 px of unlabelled settings follow.
- Redesign:
  - **"На острове":** 4 draggable rows (≡, icon, name, "Настроить…", −), with the footer "4 из 4".
  - **"Галерея":** 3 columns of 184×148 tiles, each a 160×96 preview with **static sample data**.
  - Tile states: hover shows "+", an added tile gets an accent check and ring, and when the island is full the rest dim to 50%.
  - **Settings:** each widget's settings move into a 480 px sheet.
  - **Desktop clock:** gets its own group, with swatches instead of the wheel.

**Live preview:** keep it only on Внешний вид and Остров. Use a standard segmented control, and move the caption into an (i).

**App slots:** six 86×86 tiles in one row. Empty slots are dashed with "+"; filled slots show the icon and name.

**Lists** (rules, ignored apps, music sources, agents, extensions, cities, tickers, folders): a macOS list table with 28 px rows, +/− buttons underneath, and an empty state. No Save button.

**Hotkeys:** one line per action, with a 140 px keycap recorder (not mono). Esc cancels, Backspace clears, conflicts show in red. Group them as Остров/Медиа/Захват/OBS/Слоты; the page drops to about 900 px.

**Agents:** a status subtitle with the button in a fixed column. **Code samples:** no wrapping, inside a "Примеры…" sheet.

## 4. Page structure
- **Deduplicate:**
  - "Скрывать на скриншотах": keep it only in Стриминг.
  - Glass warning: show it once, under Поверхность, and only when Glass is selected.
  - "Анимация" and "Скорость анимации": merge into one row.
- **Внешний вид:** move "Карточка музыки" to Остров › Сейчас играет. Поверхность becomes a tile picker.
- **Позиция:** split into two pop-ups, Край and Выравнивание.
- **Вкладки (2,678 px):** 7 rows (switch + ›) that open sub-pages.
- **Игры:** disable the sub-options while the overlay is off.
- **О программе:** a centred hero.
- **Text rule:** subtitles stay under 90 characters; explanations move into an (i) or a "Подробнее…" sheet.

## 5. Prioritized fixes
**P0**
- Replace in-page titles with the toolbar title; header-to-card 6 px, card-to-header 20 px.
- Footers: 6 px above, 20 px below.
- `UseLayoutRounding`/`SnapsToDevicePixels`; draw every separator.
- Turn wrapping segmented controls into pop-ups.
- Fix the truncated sidebar label and preview caption.
- Fix the floating slider values, field widths, agent buttons, weather gap and wrapped code.
- Remove every "Сохранить" and auto-commit.
- Translate the English strings and fix the German day initials.

**P1:** the Inter scale, palette, sidebar, control kit and row template above; the widgets redesign; hotkey recorders; Вкладки sub-pages; dedupe rows.

**P2:** toolbar hairline, (i) popovers, hover states and transitions, About hero, slot tiles, list tables.

**Couldn't judge from static images:** Mica, text crispness at your DPI (`widgets_full` looks blurred by the capture), hover and focus states, animation, scrollbars, light theme.
