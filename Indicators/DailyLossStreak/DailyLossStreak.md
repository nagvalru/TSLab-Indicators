# Убытков подряд за 1 день

Блок «Убытков подряд за 1 день» (`DailyLossStreak`) показывает, сколько позиций подряд скрипт закрыл с убытком или с нулевым результатом за текущий день. В отличие от штатного блока «Убытков подряд», он начинает отсчёт заново при смене даты на графике.

## Вход и выход

Найдите блок в разделе «Позиция · TT». В английской версии он называется Daily consecutive losses. Подключите источник инструмента (`SECURITY`) к единственному входу. На выходе (`DOUBLE`) вы получите целое число от нуля и выше. У блока нет параметров.

Блок учитывает только позиции текущего скрипта по подключённому инструменту. Пока позиция открыта, она на счётчик не влияет. Если скрипт открыл позицию вчера, а закрыл сегодня, её результат относится к сегодняшнему дню.

## Правила расчёта

На каждом баре блок просматривает закрытые позиции от последней к более ранним. Каждая позиция с убытком или нулевым результатом добавляет единицу. Блок останавливается, как только находит прибыльную позицию или позицию, закрытую в другой день. После прибыльного закрытия счётчик показывает ноль. Если в тот же день больше нет закрытий, показание не меняется.

Блок сравнивает дату текущего бара с датой бара, на котором скрипт закрыл позицию. Он берёт время с графика без перевода в местное время компьютера или UTC. Новый календарный день начинается в 00:00. Если в полночь свечи нет, отсчёт начинается заново на первой доступной свече нового дня. Если на ней скрипт сразу закрывает одну позицию с убытком, счётчик покажет 1. Чтобы видеть изменения в течение дня, выберите интервал меньше дня.

Блок использует тот же список закрытых позиций и тот же способ расчёта результата (`Profit()`), что и штатный блок «Убытков подряд» (`DrowdownCount`). Если несколько позиций закрылись на одном баре, оба блока обрабатывают их в одинаковом порядке. Если вместо результата позиции метод возвращает `NaN` («не число»), подсчёт на этой позиции останавливается.

В начале примера счётчик равен нулю.

| Время на графике | Событие | Значение |
| --- | --- | ---: |
| 18 октября, 23:40 | Скрипт закрыл позицию с убытком | 1 |
| 18 октября, 23:55 | Скрипт закрыл ещё одну позицию с убытком | 2 |
| 19 октября, 00:00 | Начался новый день, новых закрытий нет | 0 |
| 19 октября, 00:15 | Скрипт закрыл позицию с убытком | 1 |
| 19 октября, 00:30 | Скрипт закрыл позицию с прибылью | 0 |

Если бы в 23:55 скрипт закрыл позицию с нулевым результатом, счётчик тоже показал бы 2.

## Установка

Скачайте `dist/TSLabIndicators.dll` из той же ветки репозитория, что и это описание. Скопируйте DLL в папку дополнительных библиотек обработчиков TSLab, указанную в настройках программы. Затем перезапустите TSLab. Общая DLL содержит также остальные индикаторы репозитория.

Библиотека собрана для TSLab 3.0 и .NET 10. Для TSLab 2.x потребуется отдельная совместимая сборка.

## Проверки и сборка

Выполните обе команды в корневой папке репозитория.

~~~powershell
dotnet build .\src\TSLabIndicators\TSLabIndicators.csproj -c Release
dotnet run --project .\tests\DailyLossStreak.Tests\DailyLossStreak.Tests.csproj -c Release
~~~

Если вы установили TSLab в другую папку, добавьте к обеим командам `-p:TSLabRefsDir="C:\Path\To\TSLab"`, указав свой путь. Если `TSLab.Script.Handlers.dll` лежит отдельно, укажите папку с этим файлом в свойстве `TSLabHandlersDir`.

Тесты используют интерфейсы TSLab и штатный блок `DrowdownCount`. Они проверяют смену дня, отсутствие свечи в полночь, закрытие позиций на следующий день, нулевой результат, порядок закрытий и совпадение показаний обоих блоков в пределах одного дня.

## English

**Daily consecutive losses** (`DailyLossStreak`) counts consecutive positions the current script has closed at a loss or at break-even on the selected instrument. A profitable close resets the count. Unlike the built-in counter, this block also starts over when the date changes on the chart.

Find the block under **Позиция · TT** in TSLab 3.0. Connect the instrument source (`SECURITY`) to its only input. The output (`DOUBLE`) is a nonnegative whole number on each bar. The block has no parameters.

Open positions do not affect the count. An overnight position counts on the date of the exit bar. The block uses chart timestamps without converting them to local computer time or UTC. If there is no midnight bar, the count starts over on the first available bar of the new day. A single loss on that bar gives a reading of 1.

The block checks closed positions from newest to oldest, using the same order and `Profit()` result as the built-in `DrowdownCount` block. This includes positions closed on the same bar. The count stops at the first positive result, missing result (`NaN`), or exit on a different date.

For example, two consecutive losses bring the count from 0 to 2. The count also reaches 2 if the second position breaks even. If there are no new exits at midnight, the count returns to 0. A loss at 00:15 brings it to 1, and a profitable close at 00:30 resets it to 0.

The library targets TSLab 3.0 and .NET 10. For installation and build instructions, see the [English README](../../README_EN.md).
