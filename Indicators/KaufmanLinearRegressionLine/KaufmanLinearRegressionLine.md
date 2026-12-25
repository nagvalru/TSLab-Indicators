# KaufmanLinearRegressionLine

## Purpose

`KaufmanLinearRegressionLine` calculates the fitted value of a rolling linear regression line and returns that line as a price-like series.

The indicator is intended for Kaufman-style systems where the trading signal is derived from the direction of the regression line itself: if the line rises relative to the previous bar, the direction is bullish; if it falls, the direction is bearish.

## Назначение

`KaufmanLinearRegressionLine` рассчитывает значение линии линейной регрессии по скользящему окну и возвращает эту линию как числовой ряд.

Индикатор предназначен для систем в стиле Kaufman, где торговый сигнал берется из направления самой линии регрессии: если линия растет относительно предыдущего бара, направление считается бычьим; если падает, медвежьим.

## Parameters

- `_period` - number of bars in the rolling regression window.
- `_forecastBar` - horizontal shift of the evaluation point relative to the last bar of the current window.

## Параметры

- `_period` - количество баров в окне регрессии.
- `_forecastBar` - горизонтальное смещение точки оценки относительно последнего бара текущего окна.

## Inputs

- `Source` - input numeric series.

## Входы

- `Source` - входной числовой ряд.

## Output

- Numeric series with projected regression line values for each bar.

## Выход

- Числовой ряд со значениями линии регрессии для каждого бара.

## External links

- [BTC trend system on TSVerse](https://www.tsverse.pro/en/showcase/strategies/59/?ref=4ab9f2-a1974b)

## Внешние ссылки

- [BTC трендовая система на TSVerse](https://www.tsverse.pro/ru/showcase/strategies/59/?ref=4ab9f2-a1974b)
