# TSLab Indicators

Набор пользовательских индикаторов и служебных блоков для TSLab.

## Что находится в репозитории

- `Indicators/` - исходные `.cs` файлы индикаторов и отдельные `.md` описания.
- `src/TSLabIndicators/TSLabIndicators.csproj` - общий проект сборки всех индикаторов в одну DLL.
- `dist/TSLabIndicators.dll` - готовая DLL для загрузки в TSLab.

## Индикаторы

- [Фрактал](Indicators/FractalSwing/FractalSwing.cs) ставит отметку на баре вершины или впадины после проверки следующих баров.
- [Фрактал с подтверждением](Indicators/FractalSwingShelf/FractalSwingShelf.cs) показывает уровень с бара подтверждения и сохраняет его до следующего подтверждения.
- [Адаптивная средняя Кауфмана](Indicators/KaufmanAdaptiveAverage/KaufmanAdaptiveAverage.cs) сглаживает выбранную цену инструмента или числовой ряд. Когда значения растут или снижаются без смены направления, индикатор быстрее реагирует на изменения.
- [Канал линейной регрессии с оценкой распределения объёма](Indicators/LinearRegressionProfile/LinearRegressionProfile.cs) строит выбранную линию по последним барам. С каждым новым баром блок пересчитывает всю линию, поэтому её значения на предыдущих барах могут измениться. Блок учитывает весь объём бара в каждой полосе, если минимум бара ниже её нижней границы, а максимум выше верхней.
- [Запись в файл](Indicators/WriteToFile/WriteToFile.cs) сохраняет закрытые бары в текстовом формате TSLab. Если подключить только инструмент, в файле будет девять стандартных столбцов. Каждый подключённый числовой ряд добавляет один столбец после `VOL`.
- `KaufmanAdaptiveSMA` - адаптивная простая скользящая средняя с переменным периодом.
- `KaufmanAdaptiveHighest` - адаптивный максимум на переменном периоде.
- `KaufmanAdaptiveLowest` - адаптивный минимум на переменном периоде.
- `HasActivePositionByName` - проверка активной позиции по имени блока входа.
- `KaufmanLinearRegressionLine` - линия линейной регрессии по скользящему окну, используемая как ряд направления тренда в стратегиях Kaufman.
- `LinearRegressionEndpoint` - значение линии линейной регрессии в последней точке скользящего окна.
- `TSMADOscillator` - осциллятор Kaufman A/D (`DRF`) по `Open`, `High`, `Low`, `Close`.
- `ExponentialAlphaSmoother` - рекурсивное сглаживание с прямым параметром `alpha`.
- [Убытков подряд за 1 день](Indicators/DailyLossStreak/DailyLossStreak.md) — серия убытков с ежедневным сбросом по времени графика инструмента.

## Как загрузить DLL в TSLab

1. Скачайте файл `dist/TSLabIndicators.dll`.
2. Откройте TSLab. В программе: Файл - Настройки программы - Пути к папкам.
   Вам нужен "Путь к доп.библиотекам обработчиков"
3. Откройте путь в проводнике windows.
   Положите в папку Handlers DLL
4. Перезапустите программу TSLab
5. После загрузки блоки должны появиться в панели инструментов TSLab в соответствующих категориях.

## Как собрать DLL самостоятельно

Сборка предназначена для TSLab 3.0 (.NET 10). По умолчанию проект использует библиотеки из стандартной папки установки C:\Program Files\TSLab\TSLab 3.0:

```powershell
dotnet build .\src\TSLabIndicators\TSLabIndicators.csproj -c Release
```

Если DLL TSLab лежат в другой папке, передайте путь явно:

```powershell
dotnet build .\src\TSLabIndicators\TSLabIndicators.csproj -c Release -p:TSLabRefsDir="C:\Path\To\TSLab"
```

Готовый файл после сборки находится здесь:

```text
dist/TSLabIndicators.dll
```

## Внешние ссылки

- [BTC трендовая система на TSVerse](https://www.tsverse.pro/ru/showcase/strategies/59/?ref=4ab9f2-a1974b)
