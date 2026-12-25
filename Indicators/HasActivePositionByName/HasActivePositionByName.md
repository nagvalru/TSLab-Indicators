# Есть активная позиция по имени

Блок проверяет, есть ли на текущем баре хотя бы одна открытая позиция по выбранному сигналу входа. Он учитывает только позиции этого скрипта по подключённому инструменту.

Подключите тот же инструмент, который скрипт использует для входа. В поле **EntryBlockName** (имя блока открытия) укажите имя сигнала входа из списка позиций. Подпись блока на схеме может отличаться от имени сигнала. По умолчанию в поле стоит `openLong`. Регистр букв важен, поэтому `OpenLong` и `openLong` — разные имена. Пробелы в начале и конце имени блок отбрасывает. Если поле пустое или такого сигнала нет, блок вернёт `false`.

Допустим, вы указали `openLong`. На баре, где скрипт откроет позицию по этому сигналу, блок вернёт `true`. Если по `openLong` открыты две позиции, после закрытия одной из них результат останется `true`. На баре закрытия последней позиции по `openLong` результат станет `false`.

В этот момент у скрипта может оставаться открытая позиция по другому сигналу, например `secondBuy`. Тогда штатный блок **Есть активная позиция** по тому же инструменту по-прежнему вернёт `true`.

## Для разработчиков

Вход `SECURITY`, выход `BOOL`. Строковый параметр `EntryBlockName` не участвует в оптимизации. Оба типа в `TSLabIndicators.dll`, `HasActivePositionByName` и `ЕстьАктивнаяПозицияПоИмени`, используют один метод расчёта. Второй тип сохранён для ранее созданных скриптов.

Основной вызов `GetLastActiveForSignal` ищет активную позицию на указанном баре. Если поиск не дал результата, в режиме реального времени при выключенном `SimulatePositionOrdering` метод дополнительно проверяет, активна ли последняя позиция по этому сигналу на запрошенном баре.

## Has active position by name

The block checks whether the script has at least one open position for the selected entry signal on the current bar. It checks only this script’s positions on the connected instrument.

Connect the instrument the script uses to open positions. In **EntryBlockName**, enter the entry signal name from the list of positions. The label on the diagram may differ from the signal name. The default is `openLong`. Names are case-sensitive, so `OpenLong` and `openLong` are different names. The block ignores leading and trailing spaces. A blank or unknown name returns `false`.

Suppose you enter `openLong`. The block returns `true` on the bar where the script opens a position for that signal. If two positions are open for `openLong`, closing one leaves the result at `true`. The result changes to `false` on the bar where the last position for `openLong` closes.

At that point, the script may still have an open position for another signal, such as `secondBuy`. In that case, the built-in block that checks for any active position on the same instrument still returns `true`.

### For developers

The block has one `SECURITY` input and one `BOOL` output. The string parameter `EntryBlockName` is excluded from optimization. Both `HasActivePositionByName` and `ЕстьАктивнаяПозицияПоИмени` use the same calculation in `TSLabIndicators.dll`. The Cyrillic type is retained for existing scripts.

`GetLastActiveForSignal` looks for an active position on the requested bar. If it finds none, the block performs one additional check in real time when `SimulatePositionOrdering` is off. It checks whether the most recent position for that signal was active on the requested bar.
