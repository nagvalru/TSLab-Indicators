**TSLab Indicators**

All TSLab indicators and utility blocks in this repository are free to use. No subscription is required.

[Русский](README.md) · 💜 [Support the project](#support-the-project)

## What is in the repository

- `Indicators/` – source `.cs` files of indicators and individual `.md` descriptions.
- `src/TSLabIndicators/TSLabIndicators.csproj` – common build project for compiling all indicators into a single DLL.
- `dist/TSLabIndicators.dll` – ready-to-use DLL for loading into TSLab.

## Indicators

- [FractalSwing](Indicators/FractalSwing/FractalSwing.cs) marks a swing high or low on its original bar after checking the bars to its right.
- [FractalSwingShelf](Indicators/FractalSwingShelf/FractalSwingShelf.cs) shows the level from the confirmation bar until the next swing is confirmed.
- [KAMA](Indicators/KaufmanAdaptiveAverage/KaufmanAdaptiveAverage.cs) smooths a selected price or a numeric series. It responds faster when the input moves consistently in one direction.
- [Linear regression channel with estimated volume profile](Indicators/LinearRegressionProfile/LinearRegressionProfile.cs) plots the selected line using the most recent bars. It recalculates the entire line with each new bar, so values on earlier bars can change. The block counts the full volume of a bar in each band where the bar’s low falls below the lower edge and its high rises above the upper edge.
- [Write to file](Indicators/WriteToFile/WriteToFile.cs) saves closed bars in TSLab text format. If you connect only the instrument, the file has nine standard columns. Each numeric series you connect adds one column after `VOL`.
- [Variable-period simple moving average](Indicators/KaufmanAdaptiveSMA/KaufmanAdaptiveSMA.cs) calculates the arithmetic mean of the values in the first series. On each bar, the second series sets how many bars to include, counting the current bar. By default, 2.5 rounds to 3. Select **Round ties to even** to round 2.5 to 2.
- [Variable-period highest value](Indicators/KaufmanAdaptiveHighest/KaufmanAdaptiveHighest.cs) finds the highest value in the first series. On each bar, the second series sets how many bars to include, counting the current bar. By default, 2.5 rounds to 3. Select **Round ties to even** to round 2.5 to 2.
- [Variable-period lowest value](Indicators/KaufmanAdaptiveLowest/KaufmanAdaptiveLowest.cs) finds the lowest value in the first series. On each bar, the second series sets how many bars to include, counting the current bar. By default, 2.5 rounds to 3. Select **Round ties to even** to round 2.5 to 2.
- [Has active position by name](Indicators/HasActivePositionByName/HasActivePositionByName.md) checks whether the script has at least one open position for the specified entry signal on the selected instrument at the current bar.
- [Kaufman Linear Regression Line](Indicators/KaufmanLinearRegressionLine/KaufmanLinearRegressionLine.cs) fits a straight line to the latest input values once a full period is available. The offset selects a point on the line. The result always stays on the current bar. With zero offset and the same period, the indicator uses the same formula as Linear Regression Endpoint.
- [Linear Regression Endpoint](Indicators/LinearRegressionEndpoint/LinearRegressionEndpoint.cs) fits a straight line to the input values over the selected period and returns its value at the current bar. Until enough bars are available, the block returns the input unchanged.
- [TSMAD oscillator](Indicators/TSMADOscillator/TSMADOscillator.cs) measures the move from open to close relative to the price range. With Combine = 0, the range runs from the low to the high of the current bar. By default (Combine = 1), the block extends the range to include the previous close if it lies outside those bounds. Both settings give the same reading on the first bar because there is no previous close. Whenever the open and close are equal, the reading is 0.5.
- [Kaufman efficiency ratio](Indicators/KaufmanEfficiencyRatio/KaufmanEfficiencyRatio.cs) measures how consistently the price moved in one direction. Without smoothing, a price that stays flat for the entire period gives the same reading of 1 as a steady rise or fall. Compare the first and last prices to determine the direction.
- [Kaufman volatility](Indicators/KaufmanVolatility/KaufmanVolatility.cs) adds up absolute price changes between consecutive bars. A five-point rise followed by a return to the starting price adds ten points to the sum. The block keeps the units of the input series and does not convert price changes to percentages. Smoothing is off by default.
- [ALMA](Indicators/ALMA/ALMA.cs) calculates the Arnaud Legoux moving average. Offset selects the bar with the greatest influence on the average. Sigma controls how quickly that influence falls off with distance from the selected bar. With the default period of 9, the first nine readings are zero. The first average appears on bar 10 and uses bars 2 through 10.
- [Hull Moving Average](Indicators/HullMA/HullMA.cs) smooths price or another numeric series to show its direction. With a period of 10 and a speed of 2, the indicator uses 10-bar and 5-bar weighted averages. The first reading appears on bar 13. If you select **Zerolag** in the block properties, the line may turn sooner, but the first reading appears on bar 24. In both cases, the block returns NaN until the first reading.
- [Moving Median](Indicators/MovingMedian/MovingMedian.cs) sorts the values for the selected period in ascending order. For an odd number of bars, it selects the middle value. For an even number, it averages the two middle values. With the default period of 15, the block returns each input value unchanged for the first 15 bars. The first median appears on bar 16 and uses bars 2 through 16.
- [Geometric Mean](Indicators/GeometricMean/GeometricMean.cs) calculates a rolling average. For n positive input values, the geometric mean is the nth root of their product. The period sets the number of bars to include. With the default period of 15, the block returns the first 15 input values unchanged. It calculates the first mean on bar 16 using bars 2 through 16.
- [Keltner Channels](Indicators/KeltnerBands/KeltnerBands.cs) use a moving average of typical price as the middle line. Typical price is the average of a bar’s high, low and close. By default, each band is twice the average true range (ATR) away from the middle line. Each block plots one line, the upper band by default. To plot the entire channel, connect the same instrument to three instances of the block. Select a different line for each and keep the other settings identical.
- [Keltner Channel Width](Indicators/KBWidth/KBWidth.cs) measures the distance between the bands as a percentage of the middle line’s value. Turn on normalization to see how close the current width is to its low or high over the selected period. You can smooth either the percentage or the normalized values. Both options are off by default.
- [Supertrend with Weighted ATR](Indicators/SuperTrend/SuperTrend.cs) helps you spot a possible change in price direction. Compare two consecutive closing prices with the line’s value on the first of those bars. The indicator uses average true range (ATR) to calculate an offset from the midpoint of the bar’s high and low. More recent bars carry more weight. The first two readings are zero. With the default period of 7, the indicator first calculates the ATR offset on bar 8.
- [Chikou Span](Indicators/Chinkou/Chinkou.cs) plots each close 26 bars to the left by default. The last 26 values are zero. For example, once bar 27 closes, its closing price appears at bar 1. That price was unknown when bar 1 closed. In a strategy, compare the current close with the low and high of the candle 26 bars ago.
- [Senkou Span A](Indicators/SenkouA/SenkouA.cs) plots one edge of the Ichimoku Cloud. By default, the indicator averages the midpoints of the 9-bar and 26-bar price ranges and shifts the result 26 bars to the right. The first 52 values are zero. Bar 53 shows the level calculated at the close of bar 27.
- [Senkou Span B](Indicators/SenkouB/SenkouB.cs) plots the other edge of the Ichimoku Cloud. By default, the indicator shifts the midpoint of the 52-bar price range 26 bars to the right. The first 78 values are zero. Bar 79 shows the midpoint of the price range for bars 2 through 53.
- [Ichimoku Cloud when A ≥ B](Indicators/CloudUp/CloudUp.cs) highlights sections where Senkou Span A is at or above Senkou Span B. In those sections, the indicator plots B on odd-numbered bars and A on even-numbered bars. Count from the first bar in the price history, starting with 1. When A is below B, the output is zero, but the count continues. For the upper edge of the cloud, use the larger of the two values on each bar.
- [Ichimoku Cloud when A < B](Indicators/CloudDn/CloudDn.cs) highlights sections where Senkou Span A is below Senkou Span B. In those sections, the indicator plots B on odd-numbered bars and A on even-numbered bars. Count from the first bar in the price history, starting with 1. When A is at or above B, the output is zero, but the count continues. For the lower edge of the cloud, use the smaller of the two values on each bar.
- [Tenkan–Kijun Difference](Indicators/TenKiHisto/TenKiHisto.cs) shows how far Tenkan is above or below Kijun. Each line marks the midpoint between the highest high and the lowest low over its period. By default, the indicator subtracts the 20-bar Kijun from the 10-bar Tenkan. The first 10 readings are zero because both lines use the same bars. A histogram bar above zero means Tenkan is above Kijun.
- [Price Range Level](Indicators/SilverSen/SilverSen.cs) plots the price at a chosen percentage of the range, measured up from the lowest low. By default, the line sits 73.4% of the way up the 26-bar range. The first 26 readings are zero. On bar 27, the indicator calculates the first level using bars 2 through 27.
- [Alternating Ichimoku Cloud Edges](Indicators/IchimokuCloud/IchimokuCloud.cs) marks one edge of the cloud per bar. It plots Senkou Span B on odd-numbered bars and Senkou Span A on even-numbered bars. The block counts from the first bar in the price history, including bars with zero values. To tell whether price has left the cloud, compare it with both spans.
- [Adaptive Average with Smoothing Exponent](Indicators/AMkA/AMkA.cs) adjusts how quickly it responds to price changes. When the fast period is shorter than the slow period, the average responds faster to a sustained rise or fall than to price swings that end where they started. A higher exponent makes the average close a smaller fraction of the gap to the current price on each bar. By default, the first 11 values match the input and smoothing starts on bar 12.
- [Adaptive Average Decline](Indicators/AMkADown/AMkADown.cs) returns the current value of the average when its one-bar decline exceeds the threshold. The block uses the spread of the changes in the average and a multiplier to set the threshold. In all other cases, including a decline equal to the threshold, the block returns zero.
- [Adaptive Average Direction](Indicators/AMkASignal/AMkASignal.cs) compares the absolute change in the average over one bar with a threshold. When a positive average moves by more than the threshold, the block returns its current value with a plus sign for a rise and a minus sign for a decline. If the average is negative, a rise beyond the threshold gives a negative result and a decline gives zero. Changes at or below the threshold always give zero.
- [Adaptive Average Rise](Indicators/AMkAUp/AMkAUp.cs) returns the current average if it rises by more than the threshold in a single bar. Otherwise it returns zero.
- [Daily VWAP Using Closing Prices](Indicators/DailyCloseVWAP/DailyCloseVWAP.cs) averages closing prices starting with the first available bar of each day. Each closing price is weighted by the volume of its bar.
- [Variable-Period ATR](Indicators/VariablePeriodATR/VariablePeriodATR.cs) shows the average true range (ATR) in price units. The second input sets the period for Wilder’s smoothing on each bar. When the period changes, the block uses the ATR series calculated with that period from the start of the price history.
- [Variable-Period Lower Bollinger Band](Indicators/VariableBollingerLower/VariableBollingerLower.cs) uses the most recent values in the series. The block subtracts a specified number of standard deviations from the arithmetic mean. The second input sets the period on each bar. With a period of 1, the band matches the input series.
- [Variable-Period Upper Bollinger Band](Indicators/VariableBollingerUpper/VariableBollingerUpper.cs) uses the most recent values in the series. The block adds a specified number of standard deviations to the arithmetic mean. The second input sets the period on each bar. With a period of 1, the band matches the input series.
- [Variable-Period EMA](Indicators/VariablePeriodEMA/VariablePeriodEMA.cs) calculates the exponential moving average of the first input. The second input sets the period on each bar. Each EMA includes every bar from the start of the series, even those on which you selected a different period.
- [Variable-Period MACD](Indicators/VariablePeriodMACD/VariablePeriodMACD.cs) subtracts the slow exponential moving average (EMA) from the fast EMA. Connect the source series to the first input, the fast EMA period to the second and the slow EMA period to the third. You can change both periods on each bar.
- [Variable-Period RSI](Indicators/VariablePeriodRSI/VariablePeriodRSI.cs) compares average gains and losses. Connect the source series to the first input and the period series to the second. On each bar, the block shows the RSI you would get if you had used that bar’s period from the start of the series.
- [Variable-Period Standard Deviation](Indicators/VariablePeriodStDev/VariablePeriodStDev.cs) measures the spread of values around their mean. Connect the source series to the first input and the period series to the second. The period sets how many recent bars to include. The result uses the same units as the source series.
- [Variable-Period Stochastic %K](Indicators/VariablePeriodStochK/VariablePeriodStochK.cs) shows where the close falls within the price range for the selected period. Connect the instrument to the first input and the period series to the second. On each bar, the period specifies how many bars to include, counting the current bar.
- [Variable-Period Sum](Indicators/VariablePeriodSum/VariablePeriodSum.cs) sums the most recent values in a series. Connect a numeric series to the first input and a series of periods to the second. On each bar, the period specifies how many bars to include in the sum, counting the current bar.
- [Pearson Correlation](Indicators/PearsonCorrelation/PearsonCorrelation.cs) measures the strength and direction of the linear relationship between two numeric series over a selected number of bars. By default, the block compares 50 pairs of values, one pair per bar.
- [Flat Oscillator](Indicators/FlatOscillator/FlatOscillator.cs) compares the current bar’s full price range with the combined range of the bars immediately preceding it. The fewer bars needed to cover that range, the higher the reading.
- [Two-Factor Linear Regression](Indicators/TwoFactorLinearRegression/TwoFactorLinearRegression.cs) uses the current values of X and Y to forecast Z for the next bar. Compare the forecast on the current bar with the actual value of Z on the next bar.
- [Two-Period DEMA](Indicators/TwoPeriodDEMA/TwoPeriodDEMA.cs) calculates a double exponential moving average. You can set a separate period for each smoothing step. To match the built-in DEMA, use the same input series and set both periods to the built-in DEMA’s period.
- [ADX Variable Moving Average](Indicators/ADXVMA/ADXVMA.cs) compares the strength of directional movement with its lowest and highest values over the selected period. At the low end of the range, the current input has zero weight and the line stays flat. With a period of 10, the first ten readings are zero. On the eleventh bar, the indicator measures the change from zero, so the line can rise even if the price stays constant. Load earlier bars before interpreting the slope on the part of the chart you want to study.
- [Moving Average by Method](Indicators/AllAverages/AllAverages.cs) smooths a numeric series. The code in the MAType field determines the calculation method. The default is a 10-bar exponential moving average (EMA). If you switch to ALMA and keep the same period, the first ten readings are zero. HullMA has no readings on those bars. For Bézier smoothing, select method 9. With MaPeriod = 9, the first nine readings are zero. The block then uses the last ten prices, including the current price. With MaParam1 = 0.5, the fifth and sixth prices in that sequence carry the most weight.
- [Adaptive Moving Average Slope](Indicators/AMASlope/AMASlope.cs) shows how much the average changes in one bar, in the same units as the input. The average can keep rising during a price pullback. With the default settings, the first 22 readings are zero. On bar 23, the block updates the average for the first time, starting from the first value in the input series.
- [Modified Moving Average](Indicators/AMMA/AMMA.cs) leaves the first two values unchanged. Starting with the third bar, the line moves toward the current price. At the default period of 25, it covers 4% of the remaining gap per bar. The price may stay above the line during a brief pullback, but it may take several bars to cross below the line when the trend reverses.
- [EMA Balance of Bar Highs](Indicators/CandleAverage/CandleAverage.cs) calculates three exponential moving averages (EMAs) from bar highs. With the default settings, each bar contributes +1 if the 9-bar EMA is above the midpoint of the 25-bar and 27-bar EMAs, −1 if it is below and 0 if it is at the midpoint. The indicator averages these values over the last 31 bars. The balance starts at zero on the first bar. Until 31 bars are available, the indicator uses all available bars. The balance stays positive as long as bars with +1 outnumber those with −1, even if the price has already started to fall.
- [Corrected Moving Average](Indicators/CorrectedMA/CorrectedMA.cs) uses a 30-bar simple moving average by default. Starting on bar 31, the indicator compares the current simple moving average with its own previous reading. The line stays flat if the gap is no greater than one standard deviation of the input values. If the gap is larger, the line moves toward the simple moving average. This filters out some price swings within a trading range, but a sharp increase in volatility can delay the response to a breakout.
- [Trend-Adaptive Moving Average](Indicators/TrendAdaptiveMA/TrendAdaptiveMA.cs) can respond more quickly to a pullback as its period shortens. For each of the two previous bars, the indicator subtracts the moving average calculated with the current period from the price. If the difference goes from positive to negative or vice versa, the indicator restores the initial period. Otherwise, if price and the difference both rise or both fall, it shortens the period by one bar, down to a minimum of two bars. The new period takes effect on the next bar. The default is a simple moving average with an initial period of 20 bars.
- [Double Simple Moving Average](Indicators/DoubleSimpleMA/DoubleSimpleMA.cs) tracks a steady rise or fall in price with less lag than a simple moving average (SMA) over the same period. The indicator calculates an SMA of the price, then applies the same calculation to that average. It subtracts the second average from twice the first. Both averages use a 14-bar period by default, and the first 15 readings match the price exactly. After a jump in price, the line can rise above the new level and then turn down even if the price stays flat.
- [Exponential Smoothing](Indicators/ExponentialAlphaSmoother/ExponentialAlphaSmoother.cs) lets you set the weight of the current input with Alpha. At the default of 0.30, each result after the first combines 30% of the current input with 70% of the previous result. A lower Alpha produces a smoother line.
- [Daily consecutive losses](Indicators/DailyLossStreak/DailyLossStreak.md) counts consecutive positions the script closes at a loss or at break-even on the selected instrument. The count resets after a profitable close or when the date changes on the chart.

## How to load the DLL into TSLab

1. Download the `dist/TSLabIndicators.dll` file.
2. Open TSLab. In the program: File → Program Settings → Paths.  
   You need the "External handlers folder path".
3. Open the path in Windows Explorer.  
   Place the DLL into the `Handlers` folder.
4. Restart TSLab.
5. Once loaded, the blocks should appear in the TSLab toolbox, under their respective categories.

## How to build the DLL yourself

The library targets TSLab 3.0 (.NET 10). By default, the project references the libraries in the standard installation directory C:\Program Files\TSLab\TSLab 3.0:

```powershell
dotnet build .\src\TSLabIndicators\TSLabIndicators.csproj -c Release
```

If your TSLab DLLs are located in a different folder, pass the path explicitly:

```powershell
dotnet build .\src\TSLabIndicators\TSLabIndicators.csproj -c Release -p:TSLabRefsDir="C:\Path\To\TSLab"
```

After the build, the resulting file is located at:

```text
dist/TSLabIndicators.dll
```

## Support the project

If you find these indicators useful, you can help me improve the site, maintain the indicators and add new ones.

💜 **[Send a one-time tip](https://qr.nspk.ru/AS2A0024APNUQRTD8GMAC12MED4H9J7E)** through Russia’s Faster Payments System (SBP). You choose the amount. There’s no subscription or automatic renewal. If you open the link on a computer, scan the QR code with your banking app.

**[Subscribe to Pro on trend-team.ru](https://trend-team.ru/pricing?focus=pro) for 200 RUB per month.** Pro lets you save your results in the Lab and access lessons 5–18 of the TSLab course. You can turn off automatic renewal in your account settings.

## External links

- [BTC trend system on TSVerse](https://www.tsverse.pro/en/showcase/strategies/59/?ref=4ab9f2-a1974b)
