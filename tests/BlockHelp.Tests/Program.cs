using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Resources;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;
using TSLabIndicators;

var assembly = typeof(FractalSwing).Assembly;
var resources = new ResourceManager("TSLabIndicators.Properties.Resources", assembly);
var handlers = assembly.GetExportedTypes()
    .Where(t => !t.IsAbstract && typeof(IHandler).IsAssignableFrom(t)).ToArray();
if (handlers.Length < 440 || !handlers.Contains(typeof(Beeper)) || !handlers.Contains(typeof(BarBuySellQuantityHnd)) || !handlers.Contains(typeof(BarBuySellQuantityCompressedHnd)) || !handlers.Contains(typeof(BarBuySellQuantityCompressedCumSumHnd)) || !handlers.Contains(typeof(AvgTradeSize)) || !handlers.Contains(typeof(VoPHnd)) || !handlers.Contains(typeof(MaxBarQuantDeltaPriceHnd)) || !handlers.Contains(typeof(MaxAccumulatedQuantUniversalQuantHnd)) || !handlers.Contains(typeof(MaxAccumulatedQuantDeltaQuantHnd)) || !handlers.Contains(typeof(MaxAccumulatedQuantBuySellQuantHnd)) || !handlers.Contains(typeof(MaxAccumulatedQuantBuySellPriceHnd)) || !handlers.Contains(typeof(CompressClasteredBarsHnd)) || !handlers.Contains(typeof(ClasteredBarsHnd)) || !handlers.Contains(typeof(BaseClasterizatorHnd)) || !handlers.Contains(typeof(MaxHorizVolumesDelta)) || !handlers.Contains(typeof(ClasterVolume)) || !handlers.Contains(typeof(ClastersCount)) || !handlers.Contains(typeof(Clasterizator)) || !handlers.Contains(typeof(ClasterBuySellDelta)) || !handlers.Contains(typeof(AvgClasterVolume)) || !handlers.Contains(typeof(AMaxHorizVolumes)) || !handlers.Contains(typeof(AdaptiveHorizVolumes)) || !handlers.Contains(typeof(EhlersUltimateSmoother)) || !handlers.Contains(typeof(EhlersTrendflex)) || !handlers.Contains(typeof(EhlersSuperSmoother)) || !handlers.Contains(typeof(EhlersSuperPassbandFilter)) || !handlers.Contains(typeof(EhlersStochasticCG)) || !handlers.Contains(typeof(EhlersSinewave)) || !handlers.Contains(typeof(EhlersLeadSine)) || !handlers.Contains(typeof(EhlersRoofingFilter)) || !handlers.Contains(typeof(EhlersReflex)) || !handlers.Contains(typeof(EhlersModifiedOptimumEllipticFilter)) || !handlers.Contains(typeof(EhlersLaguerreRSI)) || !handlers.Contains(typeof(EhlersInverseFisherTransform)) || !handlers.Contains(typeof(EhlersInverseFisherRSI)) || !handlers.Contains(typeof(EhlersInstantaneousTrendline)) || !handlers.Contains(typeof(EhlersHighPass)) || !handlers.Contains(typeof(EhlersFRAMA)) || !handlers.Contains(typeof(EhlersFisherTransform)) || !handlers.Contains(typeof(EhlersDominantCyclePeriod)) || !handlers.Contains(typeof(EhlersDecyclerOscillator)) || !handlers.Contains(typeof(EhlersDecycler)) || !handlers.Contains(typeof(EhlersCyberCycle)) || !handlers.Contains(typeof(EhlersCG_Oscillator)) || !handlers.Contains(typeof(EhlersBandpass)) || !handlers.Contains(typeof(EhlersAutocorrelationPeriodogram)) || !handlers.Contains(typeof(EhlersAdaptiveCyberCycle)) || !handlers.Contains(typeof(FinInfoRtSumVolume)) || !handlers.Contains(typeof(FinInfoRtSumQty)) || !handlers.Contains(typeof(FinInfoRtReaderIsTradingEnabled)) || !handlers.Contains(typeof(FinInfoRtPrice2PrevAvg)) || !handlers.Contains(typeof(FinInfoRtPrevPrice)) || !handlers.Contains(typeof(FinInfoRtOpenPrice)) || !handlers.Contains(typeof(FinInfoRtNoDeal)) || !handlers.Contains(typeof(FinInfoRtMinDeal)) || !handlers.Contains(typeof(FinInfoRtMaxDeal)) || !handlers.Contains(typeof(FinInfoRtLastUpdate)) || !handlers.Contains(typeof(FinInfoRtLastTradeUpdate)) || !handlers.Contains(typeof(FinInfoRtLastPrice)) || !handlers.Contains(typeof(FinInfoRtDeltaSqty)) || !handlers.Contains(typeof(FinInfoRtDeltaCount)) || !handlers.Contains(typeof(FinInfoRtClosePrice)) || !handlers.Contains(typeof(FinInfoRtChangePercent)) || !handlers.Contains(typeof(FinInfoRtChange)) || !handlers.Contains(typeof(FinInfoRtAvgSell)) || !handlers.Contains(typeof(FinInfoRtAvgPrice)) || !handlers.Contains(typeof(FinInfoRtAvgBuy)) || !handlers.Contains(typeof(FinInfoReaderVolumeOfHiBidVolume)) || !handlers.Contains(typeof(FinInfoReaderVolumeOfHiAskVolume)) || !handlers.Contains(typeof(FinInfoReaderVolatility)) || !handlers.Contains(typeof(FinInfoReaderTheoreticPrice)) || !handlers.Contains(typeof(FinInfoReaderSumVolume)) || !handlers.Contains(typeof(FinInfoReaderSumQty)) || !handlers.Contains(typeof(FinInfoReaderStepPrice)) || !handlers.Contains(typeof(FinInfoReaderSellSqty)) || !handlers.Contains(typeof(FinInfoReaderSellDeposit)) || !handlers.Contains(typeof(FinInfoReaderPriceOfHiBidVolume)) || !handlers.Contains(typeof(FinInfoReaderPriceOfHiAskVolume)) || !handlers.Contains(typeof(FinInfoReaderPriceMin)) || !handlers.Contains(typeof(FinInfoReaderPriceMax)) || !handlers.Contains(typeof(FinInfoReaderPrice2PrevAvg)) || !handlers.Contains(typeof(FinInfoReaderPrevPrice)) || !handlers.Contains(typeof(FinInfoReaderOpenPrice)) || !handlers.Contains(typeof(FinInfoReaderOpenInterest)) || !handlers.Contains(typeof(FinInfoReaderNoDeal)) || !handlers.Contains(typeof(FinInfoReaderMinDeal)) || !handlers.Contains(typeof(FinInfoReaderMaxDeal)) || !handlers.Contains(typeof(FinInfoReaderLowOffer)) || !handlers.Contains(typeof(FinInfoReaderLocalDate)) || !handlers.Contains(typeof(FinInfoReaderLastUpdate)) || !handlers.Contains(typeof(FinInfoReaderLastTradeUpdate)) || !handlers.Contains(typeof(FinInfoReaderLastPrice)) || !handlers.Contains(typeof(FinInfoReaderIsTradingEnabled)) || !handlers.Contains(typeof(FinInfoReaderHighBid)) || !handlers.Contains(typeof(FinInfoReaderDeltaVolume)) || !handlers.Contains(typeof(FinInfoReaderDeltaSqtyMoment)) || !handlers.Contains(typeof(FinInfoReaderDeltaSqty)) || !handlers.Contains(typeof(FinInfoReaderDeltaCountMoment)) || !handlers.Contains(typeof(FinInfoReaderDeltaCount)) || !handlers.Contains(typeof(FinInfoReaderClosePrice)) || !handlers.Contains(typeof(FinInfoReaderChangePercent)) || !handlers.Contains(typeof(FinInfoReaderChange)) || !handlers.Contains(typeof(FinInfoReaderBuySqty)) || !handlers.Contains(typeof(FinInfoReaderBuyDeposit)) || !handlers.Contains(typeof(FinInfoReaderBidVolume)) || !handlers.Contains(typeof(FinInfoReaderBid)) || !handlers.Contains(typeof(FinInfoReaderAvgSell)) || !handlers.Contains(typeof(FinInfoReaderAvgPrice)) || !handlers.Contains(typeof(FinInfoReaderAvgBuy)) || !handlers.Contains(typeof(FinInfoReaderAskVolume)) || !handlers.Contains(typeof(FinInfoReaderAsk)) || !handlers.Contains(typeof(FinInfoReaderAllDomVolume)) || !handlers.Contains(typeof(FinInfoReaderAllBidVolume)) || !handlers.Contains(typeof(FinInfoReaderAllAskVolume)) || !handlers.Contains(typeof(QueueDelta)) || !handlers.Contains(typeof(WholeDayContractProfit)) || !handlers.Contains(typeof(WholeContractProfit)) || !handlers.Contains(typeof(AvgLinRegError)) || !handlers.Contains(typeof(SaveToScriptResult)) || !handlers.Contains(typeof(Messanger)) || !handlers.Contains(typeof(ExportTrades)) || !handlers.Contains(typeof(ExportEquityEx)) || !handlers.Contains(typeof(ExportEquity)) || !handlers.Contains(typeof(FinInfoReaderSellCount)) || !handlers.Contains(typeof(FinInfoReaderBuyCount)) || !handlers.Contains(typeof(FinInfoWriter)) || !handlers.Contains(typeof(QDelta)) || !handlers.Contains(typeof(MaxQueueQty)) || !handlers.Contains(typeof(TickVolumeDirection)) || !handlers.Contains(typeof(TradesCount)) || !handlers.Contains(typeof(TickCount)) || !handlers.Contains(typeof(SellVolumeDelta)) || !handlers.Contains(typeof(BuyVolumeDelta)) || !handlers.Contains(typeof(HorizVolumes)) || !handlers.Contains(typeof(TotalBars)) || !handlers.Contains(typeof(SessionMidPrice)) || !handlers.Contains(typeof(Pifagor)) || !handlers.Contains(typeof(NWhiteBarsInARow)) || !handlers.Contains(typeof(Normalizer01)) || !handlers.Contains(typeof(Normalizer)) || !handlers.Contains(typeof(NoCrossesCount)) || !handlers.Contains(typeof(NBlackBarsInARow)) || !handlers.Contains(typeof(NBarsUp)) || !handlers.Contains(typeof(NBarsEqual)) || !handlers.Contains(typeof(NBarsDown)) || !handlers.Contains(typeof(GetTimeframe)) || !handlers.Contains(typeof(CandleBodyComparison)) || !handlers.Contains(typeof(AtrRenkoCandles)) || !handlers.Contains(typeof(AdaptiveRenkoCandles)) || !handlers.Contains(typeof(RenkoCandles)) || !handlers.Contains(typeof(BarPriceSelector)) || !handlers.Contains(typeof(ThreeLineBreak)) || !handlers.Contains(typeof(HeikenAshiSmoothed)) || !handlers.Contains(typeof(HeikenAshi)) || !handlers.Contains(typeof(SuperSum)) || !handlers.Contains(typeof(CandleOi)) || !handlers.Contains(typeof(Renko)) || !handlers.Contains(typeof(ProfitDealsCount)) || !handlers.Contains(typeof(PosLowPrice)) || !handlers.Contains(typeof(PosIsActive)) || !handlers.Contains(typeof(PosHighPrice)) || !handlers.Contains(typeof(NoActivePosition)) || !handlers.Contains(typeof(NLastDealProfit)) || !handlers.Contains(typeof(LotsInLastTrade)) || !handlers.Contains(typeof(LossIn3LastTrades)) || !handlers.Contains(typeof(LastDealProfit)) || !handlers.Contains(typeof(LastClosedNamedPositionProfit)) || !handlers.Contains(typeof(Last3ProfitShorts)) || !handlers.Contains(typeof(Last3ProfitLongs)) || !handlers.Contains(typeof(Last3LossedShorts)) || !handlers.Contains(typeof(Last3LossedLongs)) || !handlers.Contains(typeof(Last2TradesWereShort)) || !handlers.Contains(typeof(Last2TradesWereLong)) || !handlers.Contains(typeof(Last2ProfitShorts)) || !handlers.Contains(typeof(Last2ProfitLongs)) || !handlers.Contains(typeof(Last2LossedShorts)) || !handlers.Contains(typeof(Last2LossedLongs)) || !handlers.Contains(typeof(ExitPrice)) || !handlers.Contains(typeof(ExitBarNum)) || !handlers.Contains(typeof(EntryBarNumFromSrc)) || !handlers.Contains(typeof(CumulatedLoss)) || !handlers.Contains(typeof(BarsFromLastShortClosed12)) || !handlers.Contains(typeof(BarsFromLastPositionOpen)) || !handlers.Contains(typeof(BarsFromLastPositionClosed12)) || !handlers.Contains(typeof(BarsFromLastLongClosed12)) || !handlers.Contains(typeof(BarsFromEntrySrc)) || !handlers.Contains(typeof(AllPositionsCount)) || !handlers.Contains(typeof(ActiveShortsCount)) || !handlers.Contains(typeof(ActivePositionsCount)) || !handlers.Contains(typeof(ActiveLongsCount)) || !handlers.Contains(typeof(ExtremeAtrTrailingStop)) || !handlers.Contains(typeof(PriceBasedTrailingStop)) || !handlers.Contains(typeof(AdjustedPriceTrailingStop)) || !handlers.Contains(typeof(TwoStageExtremesStop)) || !handlers.Contains(typeof(RollingExtremesStop)) || !handlers.Contains(typeof(ShrinkingWindowStop)) || !handlers.Contains(typeof(AdaptiveShadowStop)) || !handlers.Contains(typeof(AdaptiveAtrTrail)) || !handlers.Contains(typeof(FixedPercentStop)) || !handlers.Contains(typeof(AtrDistanceStop)) || !handlers.Contains(typeof(FixedStopLoss)) || !handlers.Contains(typeof(TimedStopLossPercent)) || !handlers.Contains(typeof(TimedStopLoss)) || !handlers.Contains(typeof(ProtectedBreakEvenPercent)) || !handlers.Contains(typeof(BreakEvenPercent)) || !handlers.Contains(typeof(ProtectedBreakEvenPoints)) || !handlers.Contains(typeof(BreakEvenPoints)) || !handlers.Contains(typeof(BarExtremesTrailingStop)) || !handlers.Contains(typeof(BollingerBandStop)) || !handlers.Contains(typeof(SteppedStop)) || !handlers.Contains(typeof(PositionProfitPerContract)) || !handlers.Contains(typeof(WilliamsZoneTrade)) || !handlers.Contains(typeof(WilliamsPercentRZones)) || !handlers.Contains(typeof(WilliamsPercentR)) || !handlers.Contains(typeof(WilliamsAC)) || !handlers.Contains(typeof(WilliamsAccumulationDistribution)) || !handlers.Contains(typeof(UltimateOscillator)) || !handlers.Contains(typeof(LagCompensatedStochastic)) || !handlers.Contains(typeof(EhlersStochRSI)) || !handlers.Contains(typeof(NoiseFilteredStochastic)) || !handlers.Contains(typeof(DiNapoliStochastic)) || !handlers.Contains(typeof(StochasticCyberCycle)) || !handlers.Contains(typeof(SeriesStochasticJMA)) || !handlers.Contains(typeof(StochasticJMA)) || !handlers.Contains(typeof(SeriesSlowStochastic)) || !handlers.Contains(typeof(SlowStochastic)) || !handlers.Contains(typeof(SeriesDoubleStochastic)) || !handlers.Contains(typeof(DoubleStochastic)) || !handlers.Contains(typeof(DoubleSmoothedStochastic)) || !handlers.Contains(typeof(EMAInverseFisherRSI)) || !handlers.Contains(typeof(T3RSI)) || !handlers.Contains(typeof(SyntheticSmoothedRSI)) || !handlers.Contains(typeof(SyntheticRSI)) || !handlers.Contains(typeof(SVEIFT)) || !handlers.Contains(typeof(StepRSICross)) || !handlers.Contains(typeof(StepRSI)) || !handlers.Contains(typeof(InverseFisherRSI)) || !handlers.Contains(typeof(RSX)) || !handlers.Contains(typeof(RSIFilter)) || !handlers.Contains(typeof(RSIonEMA)) || !handlers.Contains(typeof(RapidRSI)) || !handlers.Contains(typeof(LaguerreRSIvar)) || !handlers.Contains(typeof(Laguerre)) || !handlers.Contains(typeof(FigurelliRSI)) || !handlers.Contains(typeof(DynamicZoneRSI)) || !handlers.Contains(typeof(DigitalRSI)) || !handlers.Contains(typeof(RsiAdaptiveAverage)) || !handlers.Contains(typeof(CenteredWilderRSI)) || !handlers.Contains(typeof(ZeroLagMACD)) || !handlers.Contains(typeof(MacdRsiAdaptive)) || !handlers.Contains(typeof(MACDHistoAdv)) || !handlers.Contains(typeof(MACDDemaDiNapoli)) || !handlers.Contains(typeof(LeaderMACD)) || !handlers.Contains(typeof(DigitalMACD)) || !handlers.Contains(typeof(WeightedClose)) || !handlers.Contains(typeof(WATrend)) || !handlers.Contains(typeof(vTrend)) || !handlers.Contains(typeof(Vortex)) || !handlers.Contains(typeof(VKWBandsIBS)) || !handlers.Contains(typeof(VininImpulse)) || !handlers.Contains(typeof(VininI_WPR_FO)) || !handlers.Contains(typeof(VininCyberCycle)) || !handlers.Contains(typeof(VHF)) || !handlers.Contains(typeof(TTMTrend)) || !handlers.Contains(typeof(TSIndicator)) || !handlers.Contains(typeof(TSI)) || !handlers.Contains(typeof(TrueSI)) || !handlers.Contains(typeof(TrendValue)) || !handlers.Contains(typeof(TrendMagic)) || !handlers.Contains(typeof(AbsoluteChangeEMA)) || !handlers.Contains(typeof(T3CCI)) || !handlers.Contains(typeof(StDevRatio)) || !handlers.Contains(typeof(StDevNrm)) || !handlers.Contains(typeof(SSL)) || !handlers.Contains(typeof(ShaffTrend)) || !handlers.Contains(typeof(SGMAR)) || !handlers.Contains(typeof(Sadukey)) || !handlers.Contains(typeof(RWI)) || !handlers.Contains(typeof(RVI)) || !handlers.Contains(typeof(RSRank)) || !handlers.Contains(typeof(RSquared)) || !handlers.Contains(typeof(ROC)) || !handlers.Contains(typeof(RMI)) || !handlers.Contains(typeof(RBCI)) || !handlers.Contains(typeof(RAVI)) || !handlers.Contains(typeof(QQE)) || !handlers.Contains(typeof(PVT)) || !handlers.Contains(typeof(PPO)) || !handlers.Contains(typeof(PFEv3)) || !handlers.Contains(typeof(PFEv2)) || !handlers.Contains(typeof(PFE)) || !handlers.Contains(typeof(PCCI)) || !handlers.Contains(typeof(PatternFinder)) || !handlers.Contains(typeof(OBV)) || !handlers.Contains(typeof(NRTRWATR)) || !handlers.Contains(typeof(MomentumReg)) || !handlers.Contains(typeof(MomentumAnchored)) || !handlers.Contains(typeof(MFI_Williams_max)) || !handlers.Contains(typeof(MARSICD)) || !handlers.Contains(typeof(LeManTrend)) || !handlers.Contains(typeof(LaguerreFilter)) || !handlers.Contains(typeof(LaguerreCCI)) || !handlers.Contains(typeof(JFatlSpeed)) || !handlers.Contains(typeof(iVAR)) || !handlers.Contains(typeof(IBS)) || !handlers.Contains(typeof(HLVolty)) || !handlers.Contains(typeof(ForceIndex)) || !handlers.Contains(typeof(FisherRVI)) || !handlers.Contains(typeof(FisherCyberCycle)) || !handlers.Contains(typeof(FisherYur4ik)) || !handlers.Contains(typeof(FisherM11)) || !handlers.Contains(typeof(FractalDimensionIndex)) || !handlers.Contains(typeof(ElliottWaveOscillator)) || !handlers.Contains(typeof(Ergodic)) || !handlers.Contains(typeof(DetrendedPriceOscillator)) || !handlers.Contains(typeof(DeMarker)) || !handlers.Contains(typeof(CrsOscillator)) || !handlers.Contains(typeof(ChoppyMarketIndex)) || !handlers.Contains(typeof(Camarilla)) || !handlers.Contains(typeof(AtrPercent)) || !handlers.Contains(typeof(CloseAboveLowAtr)) || !handlers.Contains(typeof(AtrRangePosition)) || !handlers.Contains(typeof(Skewness)) || !handlers.Contains(typeof(AdxBandWidth)) || !handlers.Contains(typeof(BodyATR)) || !handlers.Contains(typeof(StandardErrorBands)) || !handlers.Contains(typeof(StandardErrorBandWidth)) || !handlers.Contains(typeof(StarcBands)) || !handlers.Contains(typeof(PercentOffsetSma)) || !handlers.Contains(typeof(InverseFisherStochastic)) || !handlers.Contains(typeof(MovingAverageEnvelope)) || !handlers.Contains(typeof(BollingerBandWidth)) || !handlers.Contains(typeof(HighLowBands)) || !handlers.Contains(typeof(BollingerBandsThreeInputs)) || !handlers.Contains(typeof(AccelerationBands)) || !handlers.Contains(typeof(ErrorCorrectingEma)) || !handlers.Contains(typeof(XMaSlope)) || !handlers.Contains(typeof(XMaChange)) || !handlers.Contains(typeof(VolatilityMA)) || !handlers.Contains(typeof(VaMA)) || !handlers.Contains(typeof(UllMA)) || !handlers.Contains(typeof(TwoPoleButterworthFilter)) || !handlers.Contains(typeof(TripleSimpleMA)) || !handlers.Contains(typeof(WindowTriangularMA)) || !handlers.Contains(typeof(TriangularMA)) || !handlers.Contains(typeof(ThreePoleSuperSmootherFilter)) || !handlers.Contains(typeof(ThreePoleButterworthFilter)) || !handlers.Contains(typeof(ThirdGenerationMA)) || !handlers.Contains(typeof(TillsonT3)) || !handlers.Contains(typeof(StepEma)) || !handlers.Contains(typeof(ReferenceTrendLine)) || !handlers.Contains(typeof(OptimalTrackingFilter)) || !handlers.Contains(typeof(OMA)) || !handlers.Contains(typeof(NRMA)) || !handlers.Contains(typeof(NEMA)) || !handlers.Contains(typeof(NavelSma)) || !handlers.Contains(typeof(NavelEma)) || !handlers.Contains(typeof(McGinleyDynamic)) || !handlers.Contains(typeof(SmaDeviation)) || !handlers.Contains(typeof(OpenToLwma)) || !handlers.Contains(typeof(MomentumDoubleSlope)) || !handlers.Contains(typeof(LinearRegressionSlope)) || !handlers.Contains(typeof(JsMA)) || !handlers.Contains(typeof(JMA)) || !handlers.Contains(typeof(JFatl)) || !handlers.Contains(typeof(ILRS)) || !handlers.Contains(typeof(AcceleratedHullMA)) || !handlers.Contains(typeof(HoltWintersMA)) || !handlers.Contains(typeof(GaussianFilter)) || !handlers.Contains(typeof(TrendLineMomentum)) || !handlers.Contains(typeof(FastTrendMomentum)) || !handlers.Contains(typeof(FractalAdaptiveSma)) || !handlers.Contains(typeof(FirMovingAverage)) || !handlers.Contains(typeof(AdaptiveTrendLine)) || !handlers.Contains(typeof(FastAdaptiveTrendLine)) || !handlers.Contains(typeof(ElasticVolumeWeightedMA)) || !handlers.Contains(typeof(StDevAdaptiveEMA)) || !handlers.Contains(typeof(ExponentialAverageSlope)) || !handlers.Contains(typeof(AtrAdaptiveEMA)) || !handlers.Contains(typeof(TrendAdjustedEMA)) || !handlers.Contains(typeof(DoubleSmoothedEMA)) || !handlers.Contains(typeof(EhlersLeading)) || !handlers.Contains(typeof(DoubleSimpleMA)) || !handlers.Contains(typeof(TrendAdaptiveMA)) || !handlers.Contains(typeof(CorrectedMA)) || !handlers.Contains(typeof(CandleAverage)) || !handlers.Contains(typeof(AMMA)) || !handlers.Contains(typeof(AMASlope)) || !handlers.Contains(typeof(AllAverages)) || !handlers.Contains(typeof(ADXVMA)) || !handlers.Contains(typeof(TwoPeriodDEMA)) || !handlers.Contains(typeof(TwoFactorLinearRegression)) || !handlers.Contains(typeof(FlatOscillator)) || !handlers.Contains(typeof(PearsonCorrelation)) || !handlers.Contains(typeof(VariablePeriodSum)) || !handlers.Contains(typeof(VariablePeriodStochK)) || !handlers.Contains(typeof(VariablePeriodStDev)) || !handlers.Contains(typeof(VariablePeriodRSI)) || !handlers.Contains(typeof(VariablePeriodMACD)) || !handlers.Contains(typeof(VariablePeriodEMA)) || !handlers.Contains(typeof(VariableBollingerUpper)) || !handlers.Contains(typeof(VariableBollingerLower)) || !handlers.Contains(typeof(VariablePeriodATR)) || !handlers.Contains(typeof(DailyCloseVWAP)) || !handlers.Contains(typeof(AMkAUp)) || !handlers.Contains(typeof(AMkASignal)) || !handlers.Contains(typeof(AMkADown)) || !handlers.Contains(typeof(AMkA)) || !handlers.Contains(typeof(IchimokuCloud)) || !handlers.Contains(typeof(SilverSen)) || !handlers.Contains(typeof(TenKiHisto)) || !handlers.Contains(typeof(CloudDn)) || !handlers.Contains(typeof(CloudUp)) || !handlers.Contains(typeof(SenkouB)) || !handlers.Contains(typeof(SenkouA)) || !handlers.Contains(typeof(Chinkou)) || !handlers.Contains(typeof(SuperTrend)) || !handlers.Contains(typeof(KBWidth)) || !handlers.Contains(typeof(KeltnerBands)) || !handlers.Contains(typeof(GeometricMean)) || !handlers.Contains(typeof(MovingMedian)) || !handlers.Contains(typeof(HullMA)) || !handlers.Contains(typeof(ALMA)) || !handlers.Contains(typeof(KaufmanVolatility)) || !handlers.Contains(typeof(KaufmanEfficiencyRatio)) || !handlers.Contains(typeof(WriteToFile)))
    throw new Exception($"Missing handlers, found {handlers.Length}");

foreach (var (culture, language, code) in new[] { ("ru-RU", "ru-ru", "ru"), ("en-US", "en-us", "en") })
{
    CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
    int parameters = 0;
    foreach (var type in handlers)
    {
        CheckDescription(type, type.Name);
        string? caption = type.Name switch
        {
            nameof(KaufmanEfficiencyRatio) => code == "ru" ? "Коэффициент эффективности Кауфмана" : "Kaufman efficiency ratio",
            nameof(KaufmanVolatility) => code == "ru" ? "Волатильность по Кауфману" : "Kaufman volatility",
            nameof(ALMA) => "ALMA",
            nameof(FlatOscillator) => code == "ru" ? "Осциллятор флета" : "Flat Oscillator",
            nameof(TwoFactorLinearRegression) => code == "ru" ? "Линейная регрессия по двум факторам" : "Two-Factor Linear Regression",
            nameof(TwoPeriodDEMA) => code == "ru" ? "DEMA с двумя периодами" : "Two-Period DEMA",
            nameof(ADXVMA) => code == "ru" ? "Адаптивная средняя ADXVMA" : "ADX Variable Moving Average",
            nameof(AllAverages) => code == "ru" ? "Скользящая средняя с выбором метода" : "Moving Average by Method",
            nameof(TrendAdaptiveMA) => code == "ru" ? "Средняя с адаптивным периодом" : "Trend-Adaptive Moving Average",
            nameof(DoubleSimpleMA) => code == "ru" ? "Двойная простая скользящая средняя" : "Double Simple Moving Average",
            nameof(EhlersLeading) => code == "ru" ? "Опережающий индикатор Элерса" : "Ehlers Leading Indicator",
            nameof(DoubleSmoothedEMA) => code == "ru" ? "EMA с двойным сглаживанием" : "Double-Smoothed EMA",
            nameof(TrendAdjustedEMA) => code == "ru" ? "EMA с поправкой на тренд" : "Trend-Adjusted EMA",
            nameof(AtrAdaptiveEMA) => code == "ru" ? "EMA с адаптацией по ATR" : "ATR-Adaptive EMA",
            nameof(ExponentialAverageSlope) => code == "ru" ? "Наклон EMA" : "EMA Slope",
            nameof(StDevAdaptiveEMA) => code == "ru" ? "EMA с адаптацией по стандартному отклонению" : "Standard Deviation Adaptive EMA",
            nameof(ElasticVolumeWeightedMA) => code == "ru" ? "Эластичная средняя с учётом объёма" : "Elastic Volume Weighted Moving Average",
            nameof(FastAdaptiveTrendLine) => code == "ru" ? "Быстрая линия тренда FATL" : "Fast Adaptive Trend Line (FATL)",
            nameof(AdaptiveTrendLine) => code == "ru" ? "Линия тренда FATL или SATL" : "FATL or SATL Trend Line",
            nameof(FirMovingAverage) => code == "ru" ? "Скользящая средняя FIR" : "FIR Moving Average",
            nameof(FractalAdaptiveSma) => code == "ru" ? "Фрактальная средняя FRASMA" : "Fractal Simple Moving Average (FRASMA)",
            nameof(FastTrendMomentum) => code == "ru" ? "Импульс быстрой линии FTLM" : "Fast Trend Line Momentum (FTLM)",
            nameof(AcceleratedHullMA) => code == "ru" ? "Ускоренная средняя Халла" : "Accelerated Hull Moving Average",
            nameof(JMA) => code == "ru" ? "Адаптивная средняя с настройкой фазы (JMA)" : "Adaptive Moving Average with Phase Control (JMA)",
            nameof(MomentumDoubleSlope) => code == "ru" ? "Двойной наклон темпа изменения цены" : "Double Slope of Price Momentum",
            nameof(OpenToLwma) => code == "ru" ? "Цена открытия относительно LWMA" : "Open Relative to LWMA",
            nameof(SmaDeviation) => code == "ru" ? "Отклонение от простой скользящей средней" : "Deviation from the Simple Moving Average",
            nameof(NavelEma) => code == "ru" ? "EMA взвешенной цены свечи" : "EMA of Weighted Bar Prices",
            nameof(NavelSma) => code == "ru" ? "SMA взвешенной цены свечи" : "SMA of Weighted Bar Prices",
            nameof(OMA) => code == "ru" ? "Скользящая средняя OMA" : "One More Average (OMA)",
            nameof(OptimalTrackingFilter) => code == "ru" ? "Оптимальный следящий фильтр Элерса" : "Optimal Tracking Filter",
            nameof(NRMA) => code == "ru" ? "Адаптивная средняя (NRMA)" : "Adaptive Moving Average (NRMA)",
            nameof(NEMA) => code == "ru" ? "Многократная экспоненциальная средняя (NEMA)" : "N-Tuple Exponential Moving Average (NEMA)",
            nameof(McGinleyDynamic) => code == "ru" ? "Динамическая средняя Макгинли" : "McGinley Dynamic",
            nameof(LinearRegressionSlope) => code == "ru" ? "Наклон линейной регрессии" : "Linear Regression Slope",
            nameof(JsMA) => code == "ru" ? "Дважды сглаженная DEMA (JsMA)" : "Double-Smoothed DEMA (JsMA)",
            nameof(JFatl) => code == "ru" ? "Сглаженная быстрая линия тренда (JFatl)" : "Smoothed Fast Trend Line (JFatl)",
            nameof(ILRS) => code == "ru" ? "Средняя с учётом наклона (ILRS)" : "Slope-Adjusted Average (ILRS)",
            nameof(HoltWintersMA) => code == "ru" ? "Средняя Хольта и Уинтерса с ускорением" : "Holt-Winters MA with Acceleration",
            nameof(GaussianFilter) => code == "ru" ? "Фильтр Гаусса" : "Gaussian Filter",
            nameof(AdaptiveShadowStop) => code == "ru" ? "Адаптивный стоп по экстремумам" : "Adaptive High-Low Stop",
            nameof(ShrinkingWindowStop) => code == "ru" ? "Стоп с сокращением периода" : "Shortening Lookback Stop",
            nameof(RollingExtremesStop) => code == "ru" ? "Стоп по экстремумам с ограничением" : "High-Low Stop with a Distance Limit",
            nameof(TwoStageExtremesStop) => code == "ru" ? "Двухэтапный стоп по экстремумам" : "Two-Stage High-Low Stop",
            nameof(AdjustedPriceTrailingStop) => code == "ru" ? "Следящий стоп в единицах цены" : "Trailing Stop in Price Units",
            nameof(PriceBasedTrailingStop) => code == "ru" ? "Следящий стоп от цены свечи" : "Trailing Stop Based on Bar Price",
            nameof(ExtremeAtrTrailingStop) => code == "ru" ? "Стоп по ATR от экстремума позиции" : "ATR Stop from the Position High or Low",
            nameof(AdaptiveAtrTrail) => code == "ru" ? "Следящий стоп по ATR" : "Adaptive ATR Trailing Stop",
            nameof(FixedPercentStop) => code == "ru" ? "Стоп с фиксированным процентом" : "Fixed Percentage Stop",
            nameof(AtrDistanceStop) => code == "ru" ? "Стоп по ATR (SMA)" : "ATR Stop (SMA)",
            nameof(FixedStopLoss) => code == "ru" ? "Стоп на фиксированном расстоянии" : "Fixed-Distance Stop",
            nameof(TimedStopLossPercent) => code == "ru" ? "Процентный стоп по числу баров" : "Two-Stage Percentage Stop",
            nameof(TimedStopLoss) => code == "ru" ? "Стоп по числу баров" : "Two-Stage Stop by Bar Count",
            nameof(ProtectedBreakEvenPercent) => code == "ru" ? "Процентный стоп с переносом в безубыток" : "Percentage Stop with Break-Even Trigger",
            nameof(BreakEvenPercent) => code == "ru" ? "Безубыток в процентах" : "Percentage Break-Even Stop",
            nameof(ProtectedBreakEvenPoints) => code == "ru" ? "Стоп с переносом в безубыток" : "Stop Loss with Break-Even Trigger",
            nameof(BreakEvenPoints) => code == "ru" ? "Безубыток с отступом" : "Break-Even Stop with Offset",
            nameof(ActiveLongsCount) => code == "ru" ? "Количество активных длинных позиций" : "Active Long Position Count",
            nameof(ActivePositionsCount) => code == "ru" ? "Количество активных позиций" : "Active Position Count",
            nameof(ActiveShortsCount) => code == "ru" ? "Количество активных коротких позиций" : "Active Short Position Count",
            nameof(AllPositionsCount) => code == "ru" ? "Количество всех позиций" : "Total Position Count",
            nameof(BarsFromEntrySrc) => code == "ru" ? "Баров с момента входа в позицию" : "Bars Since Entry",
            nameof(BarsFromLastLongClosed12) => code == "ru" ? "Баров с момента закрытия длинной позиции" : "Bars Since Long Exit",
            nameof(BarsFromLastPositionClosed12) => code == "ru" ? "Баров с момента закрытия позиции" : "Bars Since Exit",
            nameof(BarsFromLastPositionOpen) => code == "ru" ? "Баров с момента последнего входа" : "Bars Since Last Entry",
            nameof(BarsFromLastShortClosed12) => code == "ru" ? "Баров с момента закрытия короткой позиции" : "Bars Since Short Exit",
            nameof(CumulatedLoss) => code == "ru" ? "Накопленный убыток" : "Cumulative Loss",
            nameof(EntryBarNumFromSrc) => code == "ru" ? "Номер бара входа в последнюю закрытую позицию" : "Entry Bar of Last Closed Position",
            nameof(ExitBarNum) => code == "ru" ? "Номер бара выхода из позиции" : "Position Exit Bar Number",
            nameof(ExitPrice) => code == "ru" ? "Цена выхода из позиции" : "Position Exit Price",
            nameof(Last2LossedLongs) => code == "ru" ? "Две убыточные длинные позиции подряд" : "Two Consecutive Losing Long Positions",
            nameof(Last2LossedShorts) => code == "ru" ? "Две убыточные короткие позиции подряд" : "Two Consecutive Losing Short Positions",
            nameof(Last2ProfitLongs) => code == "ru" ? "Две прибыльные длинные позиции подряд" : "Two Consecutive Profitable Long Positions",
            nameof(Last2ProfitShorts) => code == "ru" ? "Две прибыльные короткие позиции подряд" : "Two Consecutive Profitable Short Positions",
            nameof(Last2TradesWereLong) => code == "ru" ? "Две длинные позиции подряд" : "Two Consecutive Long Positions",
            nameof(Last2TradesWereShort) => code == "ru" ? "Две короткие позиции подряд" : "Two Consecutive Short Positions",
            nameof(Last3LossedLongs) => code == "ru" ? "Три убыточные длинные позиции подряд" : "Three Consecutive Losing Long Positions",
            nameof(Last3LossedShorts) => code == "ru" ? "Три убыточные короткие позиции подряд" : "Three Consecutive Losing Short Positions",
            nameof(Last3ProfitLongs) => code == "ru" ? "Три прибыльные длинные позиции подряд" : "Three Consecutive Profitable Long Positions",
            nameof(Last3ProfitShorts) => code == "ru" ? "Три прибыльные короткие позиции подряд" : "Three Consecutive Profitable Short Positions",
            nameof(LastClosedNamedPositionProfit) => code == "ru" ? "Прибыль последней закрытой позиции по имени" : "Profit of the Last Closed Position by Entry Name",
            nameof(LastDealProfit) => code == "ru" ? "Прибыль последней закрытой позиции" : "Profit of the Last Closed Position",
            nameof(LossIn3LastTrades) => code == "ru" ? "Три убыточные позиции подряд" : "Three Consecutive Losing Positions",
            nameof(LotsInLastTrade) => code == "ru" ? "Размер последней закрытой позиции в лотах" : "Last Closed Position Size in Lots",
            nameof(NLastDealProfit) => code == "ru" ? "Прибыль N-й закрытой позиции с конца" : "Profit of the Nth Most Recently Closed Position",
            nameof(ProfitDealsCount) => code == "ru" ? "Всего прибыльных сделок" : "Total Winning Trades",
            nameof(Renko) => code == "ru" ? "Середина блока Ренко" : "Renko Brick Midpoint",
            nameof(CandleOi) => code == "ru" ? "Свечи открытого интереса" : "Open Interest Candles",
            nameof(SuperSum) => code == "ru" ? "Сумма нескольких рядов" : "Sum of Multiple Series",
            nameof(HeikenAshi) => code == "ru" ? "Свечи Хейкен Аши" : "Heikin-Ashi Candles",
            nameof(HeikenAshiSmoothed) => code == "ru" ? "Сглаженные свечи Хейкен Аши" : "Smoothed Heikin-Ashi Candles",
            nameof(ThreeLineBreak) => code == "ru" ? "Свечи по пробою диапазона" : "Range Breakout Candles",
            nameof(BarPriceSelector) => code == "ru" ? "Выбор цены свечи" : "Bar Price Selector",
            nameof(RenkoCandles) => code == "ru" ? "Свечи Ренко" : "Renko Candles",
            nameof(AdaptiveRenkoCandles) => code == "ru" ? "Адаптивные свечи Ренко" : "Adaptive Renko Candles",
            nameof(AtrRenkoCandles) => code == "ru" ? "Свечи Ренко по ATR" : "ATR Renko Candles",
            nameof(CandleBodyComparison) => code == "ru" ? "Сравнение тел свечей" : "Candle Body Comparison",
            nameof(GetTimeframe) => code == "ru" ? "Оценка таймфрейма" : "Estimated Timeframe",
            nameof(NBarsDown) => code == "ru" ? "Снижения подряд" : "Consecutive Declines",
            nameof(NBarsEqual) => code == "ru" ? "Значение без изменений" : "Unchanged Values",
            nameof(NBarsUp) => code == "ru" ? "Рост подряд" : "Consecutive Increases",
            nameof(NBlackBarsInARow) => code == "ru" ? "Медвежьи свечи подряд" : "Consecutive Bearish Candles",
            nameof(NoCrossesCount) => code == "ru" ? "Бары без пересечения" : "Bars Without a Cross",
            nameof(Normalizer) => code == "ru" ? "Нормализатор" : "Normalizer",
            nameof(Normalizer01) => code == "ru" ? "Нормализатор от 0 до 1" : "Normalizer (0 to 1)",
            nameof(FinInfoWriter) => code == "ru" ? "Запись снимков FinInfo" : "Record FinInfo Snapshots",
            nameof(FinInfoReaderBuyCount) => code == "ru" ? "Число заявок на покупку из архива FinInfo" : "Archived Buy Order Count",
            nameof(FinInfoReaderSellCount) => code == "ru" ? "Число заявок на продажу из архива FinInfo" : "Archived Sell Order Count",
            nameof(ExportEquity) => code == "ru" ? "Выгрузка дохода по часам" : "Hourly Profit Export",
            nameof(ExportEquityEx) => code == "ru" ? "Выгрузка дохода с учётом цены пункта" : "Profit Export with Point Value",
            nameof(ExportTrades) => code == "ru" ? "Выгрузка закрытых позиций" : "Closed Position Export",
            nameof(Messanger) => code == "ru" ? "Сообщение на последнем закрытом баре" : "Last Closed Bar Message",
            nameof(SaveToScriptResult) => code == "ru" ? "Записать результат скрипта" : "Save Script Result",
            nameof(AvgLinRegError) => code == "ru" ? "Средняя относительная ошибка линейной регрессии" : "Mean Relative Error of Linear Regression",
            nameof(WholeContractProfit) => code == "ru" ? "Вся прибыль на контракт" : "Total Profit per Contract",
            nameof(WholeDayContractProfit) => code == "ru" ? "Прибыль за день на контракт" : "Daily Profit per Contract",
            nameof(QueueDelta) => code == "ru" ? "История разности объёмов в стакане" : "Order Book Volume Difference History",
            nameof(FinInfoReaderAllAskVolume) => code == "ru" ? "Суммарный объём заявок на продажу из архива FinInfo" : "Archived Total Ask Volume",
            nameof(FinInfoReaderAllBidVolume) => code == "ru" ? "Суммарный объём заявок на покупку из архива FinInfo" : "Archived Total Bid Volume",
            nameof(FinInfoReaderAllDomVolume) => code == "ru" ? "Суммарный объём заявок в стакане из архива FinInfo" : "Archived Total Order Book Volume",
            nameof(FinInfoReaderAsk) => code == "ru" ? "Лучшая цена продажи из архива FinInfo" : "Archived Best Ask Price",
            nameof(FinInfoReaderAskVolume) => code == "ru" ? "Объём по лучшей цене продажи из архива FinInfo" : "Archived Best Ask Size",
            nameof(FinInfoReaderAvgBuy) => code == "ru" ? "Средний объём заявки на покупку из архива FinInfo" : "Archived Average Buy Order Size",
            nameof(FinInfoReaderAvgPrice) => code == "ru" ? "Средняя цена из архива FinInfo" : "Archived Average Price",
            nameof(FinInfoReaderAvgSell) => code == "ru" ? "Средний объём заявки на продажу из архива FinInfo" : "Archived Average Sell Order Size",
            nameof(FinInfoReaderBid) => code == "ru" ? "Лучшая цена покупки из архива FinInfo" : "Archived Best Bid Price",
            nameof(FinInfoReaderDeltaSqtyMoment) => code == "ru" ? "Изменение дельты объёма заявок из архива FinInfo" : "Change in Archived Order Volume Delta",
            nameof(FinInfoReaderDeltaVolume) => code == "ru" ? "Дельта объёма в стакане из архива FinInfo" : "Archived Order Book Volume Delta",
            nameof(FinInfoReaderHighBid) => code == "ru" ? "Наибольшая цена спроса из архива FinInfo" : "Archived Highest Bid Price",
            nameof(FinInfoReaderIsTradingEnabled) => code == "ru" ? "Статус торгов из архива FinInfo" : "Archived Trading Status",
            nameof(FinInfoReaderLastPrice) => code == "ru" ? "Цена последней сделки из архива FinInfo" : "Archived Last Trade Price",
            nameof(FinInfoReaderLastTradeUpdate) => code == "ru" ? "Время последней сделки из архива FinInfo" : "Archived Last Trade Time",
            nameof(FinInfoReaderLastUpdate) => code == "ru" ? "Время обновления из архива FinInfo" : "Archived Update Time",
            nameof(FinInfoReaderLocalDate) => code == "ru" ? "Время записи снимка FinInfo" : "FinInfo Snapshot Recording Time",
            nameof(FinInfoReaderLowOffer) => code == "ru" ? "Наименьшая цена предложения из архива FinInfo" : "Archived Lowest Ask Price",
            nameof(FinInfoReaderMaxDeal) => code == "ru" ? "Максимальная цена сделки из архива FinInfo" : "Archived Highest Trade Price",
            nameof(FinInfoReaderMinDeal) => code == "ru" ? "Минимальная цена сделки из архива FinInfo" : "Archived Lowest Trade Price",
            nameof(FinInfoReaderNoDeal) => code == "ru" ? "Число сделок за день из архива FinInfo" : "Archived Daily Trade Count",
            nameof(FinInfoReaderOpenInterest) => code == "ru" ? "Открытый интерес из архива FinInfo" : "Archived Open Interest",
            nameof(FinInfoReaderOpenPrice) => code == "ru" ? "Цена открытия сессии из архива FinInfo" : "Archived Session Open",
            nameof(FinInfoReaderPrevPrice) => code == "ru" ? "Цена последней сделки предыдущего торгового дня из архива FinInfo" : "Archived Last Trade Price for the Previous Trading Day",
            nameof(FinInfoReaderPrice2PrevAvg) => code == "ru" ? "Цена последней сделки относительно оценки предыдущего дня из архива FinInfo" : "Archived Last Trade Price Relative to the Previous Day’s Valuation",
            nameof(FinInfoReaderPriceMax) => code == "ru" ? "Верхний лимит цены из архива FinInfo" : "Archived Upper Price Limit",
            nameof(FinInfoReaderPriceMin) => code == "ru" ? "Нижний лимит цены из архива FinInfo" : "Archived Lower Price Limit",
            nameof(FinInfoReaderPriceOfHiAskVolume) => code == "ru" ? "Цена уровня с наибольшим объёмом заявок на продажу из архива FinInfo" : "Archived Price of the Largest Ask Level",
            nameof(FinInfoReaderPriceOfHiBidVolume) => code == "ru" ? "Цена уровня с наибольшим объёмом заявок на покупку из архива FinInfo" : "Archived Price of the Largest Bid Level",
            nameof(FinInfoReaderSellDeposit) => code == "ru" ? "Гарантийное обеспечение продавца из архива FinInfo" : "Archived Seller Margin",
            nameof(FinInfoReaderSellSqty) => code == "ru" ? "Объём заявок на продажу из архива FinInfo" : "Archived Sell Order Volume",
            nameof(FinInfoReaderStepPrice) => code == "ru" ? "Стоимость шага цены из архива FinInfo" : "Archived Tick Value",
            nameof(FinInfoReaderSumQty) => code == "ru" ? "Объём сделок из архива FinInfo" : "Archived Trade Volume",
            nameof(FinInfoReaderSumVolume) => code == "ru" ? "Денежный оборот из архива FinInfo" : "Archived Trade Turnover",
            nameof(FinInfoReaderTheoreticPrice) => code == "ru" ? "Теоретическая цена опциона из архива FinInfo" : "Archived Theoretical Option Price",
            nameof(FinInfoReaderVolatility) => code == "ru" ? "Волатильность из архива FinInfo" : "Archived Volatility",
            nameof(FinInfoReaderVolumeOfHiAskVolume) => code == "ru" ? "Наибольший объём заявок на продажу из архива FinInfo" : "Archived Largest Ask Size",
            nameof(FinInfoReaderVolumeOfHiBidVolume) => code == "ru" ? "Наибольший объём заявок на покупку из архива FinInfo" : "Archived Largest Bid Size",
            nameof(FinInfoRtAvgBuy) => code == "ru" ? "Средний объём заявки на покупку по текущему снимку FinInfo" : "Current Average Buy Order Size",
            nameof(FinInfoRtAvgPrice) => code == "ru" ? "Средняя цена по текущему снимку FinInfo" : "Current Average Price",
            nameof(FinInfoRtAvgSell) => code == "ru" ? "Средний объём заявки на продажу по текущему снимку FinInfo" : "Current Average Sell Order Size",
            nameof(FinInfoRtChange) => code == "ru" ? "Изменение цены по текущему снимку FinInfo" : "Current Price Change",
            nameof(FinInfoRtChangePercent) => code == "ru" ? "Изменение цены в процентах по текущему снимку FinInfo" : "Current Percentage Price Change",
            nameof(FinInfoRtClosePrice) => code == "ru" ? "Цена закрытия по текущему снимку FinInfo" : "Current Closing Price",
            nameof(FinInfoRtDeltaCount) => code == "ru" ? "Дельта заявок по текущему снимку FinInfo" : "Current Order Count Delta",
            nameof(FinInfoRtDeltaSqty) => code == "ru" ? "Дельта объёма заявок по текущему снимку FinInfo" : "Current Order Volume Delta",
            nameof(FinInfoRtLastPrice) => code == "ru" ? "Цена последней сделки по текущему снимку FinInfo" : "Current Last Trade Price",
            nameof(FinInfoRtLastTradeUpdate) => code == "ru" ? "Время последней сделки по текущему снимку FinInfo" : "Current Last Trade Time",
            nameof(FinInfoRtLastUpdate) => code == "ru" ? "Время обновления по текущему снимку FinInfo" : "Current Update Time",
            nameof(FinInfoRtMaxDeal) => code == "ru" ? "Максимальная цена сделки по текущему снимку FinInfo" : "Current Highest Trade Price",
            nameof(FinInfoRtMinDeal) => code == "ru" ? "Минимальная цена сделки по текущему снимку FinInfo" : "Current Lowest Trade Price",
            nameof(FinInfoRtNoDeal) => code == "ru" ? "Число сделок по текущему снимку FinInfo" : "Current Daily Trade Count",
            nameof(FinInfoRtOpenPrice) => code == "ru" ? "Цена открытия по текущему снимку FinInfo" : "Current Session Open Price",
            nameof(FinInfoRtPrevPrice) => code == "ru" ? "Цена последней сделки предыдущего дня по текущему снимку FinInfo" : "Last Trade Price for the Previous Trading Day",
            nameof(FinInfoRtPrice2PrevAvg) => code == "ru" ? "Цена последней сделки относительно оценки предыдущего дня по текущему снимку FinInfo" : "Current Last Trade Price Relative to the Previous Day’s Valuation",
            nameof(FinInfoRtReaderIsTradingEnabled) => code == "ru" ? "Статус торгов по текущему снимку FinInfo" : "Current Trading Status",
            nameof(FinInfoRtSumQty) => code == "ru" ? "Объём сделок по текущему снимку FinInfo" : "Current Trade Volume",
            nameof(FinInfoRtSumVolume) => code == "ru" ? "Денежный оборот по текущему снимку FinInfo" : "Current Trade Turnover",
            nameof(EhlersAdaptiveCyberCycle) => code == "ru" ? "Адаптивный киберцикл Элерса" : "Ehlers Adaptive Cyber Cycle",
            nameof(EhlersAutocorrelationPeriodogram) => code == "ru" ? "Автокорреляционная периодограмма Элерса" : "Ehlers Autocorrelation Periodogram",
            nameof(EhlersBandpass) => code == "ru" ? "Полосовой фильтр Элерса" : "Ehlers Bandpass Filter",
            nameof(EhlersCG_Oscillator) => code == "ru" ? "Осциллятор центра тяжести Элерса" : "Ehlers Center of Gravity Oscillator",
            nameof(EhlersCyberCycle) => code == "ru" ? "Киберцикл Элерса" : "Ehlers Cyber Cycle",
            nameof(EhlersDecycler) => code == "ru" ? "Фильтр тренда Элерса (Decycler)" : "Ehlers Decycler",
            nameof(EhlersDecyclerOscillator) => code == "ru" ? "Разность линий Decycler (%)" : "Decycler Spread (%)",
            nameof(EhlersDominantCyclePeriod) => code == "ru" ? "Период преобладающего цикла Элерса" : "Ehlers Dominant Cycle Period",
            nameof(EhlersFisherTransform) => code == "ru" ? "Преобразование Фишера Элерса" : "Ehlers Fisher Transform",
            nameof(EhlersFRAMA) => code == "ru" ? "Фрактальная адаптивная средняя Элерса (FRAMA)" : "Ehlers Fractal Adaptive Moving Average (FRAMA)",
            nameof(EhlersHighPass) => code == "ru" ? "Фильтр верхних частот Элерса" : "Ehlers High-Pass Filter",
            nameof(EhlersInstantaneousTrendline) => code == "ru" ? "Мгновенная линия тренда Элерса" : "Ehlers Instantaneous Trendline",
            nameof(EhlersInverseFisherRSI) => code == "ru" ? "Обратное преобразование Фишера для RSI Уайлдера" : "Inverse Fisher Transform of Wilder's RSI",
            nameof(EhlersInverseFisherTransform) => code == "ru" ? "Обратное преобразование Фишера Элерса" : "Ehlers Inverse Fisher Transform",
            nameof(EhlersLaguerreRSI) => code == "ru" ? "RSI Лагерра с двумя этапами сглаживания" : "Laguerre RSI with Two Smoothing Stages",
            nameof(EhlersModifiedOptimumEllipticFilter) => code == "ru" ? "Модифицированный эллиптический фильтр Элерса" : "Ehlers Modified Optimum Elliptic Filter",
            nameof(EhlersReflex) => code == "ru" ? "Индикатор Reflex Элерса" : "Ehlers Reflex",
            nameof(EhlersRoofingFilter) => code == "ru" ? "Фильтр Элерса (Roofing Filter)" : "Ehlers Roofing Filter",
            nameof(EhlersSinewave) => code == "ru" ? "Синусоида Элерса" : "Ehlers Sinewave",
            nameof(EhlersStochasticCG) => code == "ru" ? "Стохастик центра тяжести Элерса" : "Ehlers Stochastic CG",
            nameof(EhlersSuperPassbandFilter) => code == "ru" ? "Фильтр Элерса (Super Passband)" : "Ehlers Super Passband Filter",
            nameof(EhlersSuperSmoother) => code == "ru" ? "Двухполюсный фильтр Элерса (SuperSmoother)" : "Ehlers Two-Pole SuperSmoother",
            nameof(EhlersTrendflex) => code == "ru" ? "Индикатор Trendflex Элерса" : "Ehlers Trendflex",
            nameof(EhlersUltimateSmoother) => code == "ru" ? "Фильтр Элерса Ultimate Smoother" : "Ehlers Ultimate Smoother",
            nameof(AdaptiveHorizVolumes) => code == "ru" ? "Цена кластера с переменным порогом объёма" : "Variable Volume Threshold Price",
            nameof(AMaxHorizVolumes) => code == "ru" ? "Цена кластера с максимальным объёмом" : "Maximum Volume Cluster Price",
            nameof(AvgClasterVolume) => code == "ru" ? "Средний объём кластера" : "Average Cluster Volume",
            nameof(ClasterBuySellDelta) => code == "ru" ? "Дельта по кластерам в кеше" : "Cluster Delta Cache",
            nameof(Clasterizator) => code == "ru" ? "Сделки по кластерам в кеше" : "Cluster Trade Cache",
            nameof(ClastersCount) => code == "ru" ? "Число кластеров" : "Cluster Count",
            nameof(ClasterVolume) => code == "ru" ? "Объём по кластерам в кеше" : "Cluster Volume Cache",
            nameof(MaxHorizVolumesDelta) => code == "ru" ? "Дельта кластера с максимальным объёмом" : "Maximum Volume Cluster Delta",
            nameof(BaseClasterizatorHnd) => code == "ru" ? "Объём покупок и продаж по ценам в кеше" : "Buy and Sell Volume Cache by Price",
            nameof(ClasteredBarsHnd) => code == "ru" ? "Объём покупок и продаж по кластерам в кеше" : "Buy and Sell Volume Cache by Cluster",
            nameof(CompressClasteredBarsHnd) => code == "ru" ? "Сжатие объёмов по кластерам в кеше" : "Compress Cached Cluster Volumes",
            nameof(MaxAccumulatedQuantBuySellPriceHnd) => code == "ru" ? "Цена кластера с максимальным накопленным объёмом" : "Price at Peak Accumulated Volume",
            nameof(MaxAccumulatedQuantBuySellQuantHnd) => code == "ru" ? "Максимальный накопленный объём в кластере" : "Peak Accumulated Cluster Volume",
            nameof(MaxAccumulatedQuantDeltaQuantHnd) => code == "ru" ? "Экстремум накопленной дельты по кластерам" : "Extreme Accumulated Cluster Delta",
            nameof(MaxAccumulatedQuantUniversalQuantHnd) => code == "ru" ? "Объём сделок в выбранном кластере" : "Trade Volume in the Peak Cluster",
            nameof(MaxBarQuantDeltaPriceHnd) => code == "ru" ? "Цена кластера с экстремальной дельтой на баре" : "Price of the Extreme Delta Cluster per Bar",
            nameof(VoPHnd) => code == "ru" ? "Граница области объёма на баре" : "Volume Value Area Boundary per Bar",
            nameof(AvgTradeSize) => code == "ru" ? "Средний размер сделки с начала расчёта" : "Cumulative Average Trade Size",
            nameof(BarBuySellQuantityCompressedCumSumHnd) => code == "ru" ? "Объём сделок с начала сжатого бара" : "Cumulative Trade Volume Within a Compressed Bar",
            nameof(BarBuySellQuantityCompressedHnd) => code == "ru" ? "Объём сделок за сжатый бар" : "Trade Volume per Compressed Bar",
            nameof(BarBuySellQuantityHnd) => code == "ru" ? "Объём сделок за бар" : "Trade Volume per Bar",
            nameof(Beeper) => code == "ru" ? "Звуковой сигнал на последнем закрытом баре" : "Last Closed Bar Sound Alert",
            nameof(EhlersLeadSine) => code == "ru" ? "Линия LeadSine Элерса" : "Ehlers LeadSine",
            nameof(FinInfoReaderDeltaSqty) => code == "ru" ? "Дельта объёма заявок из архива FinInfo" : "Archived Order Volume Delta",
            nameof(FinInfoReaderDeltaCountMoment) => code == "ru" ? "Изменение дельты заявок из архива FinInfo" : "Change in Archived Order Count Delta",
            nameof(FinInfoReaderDeltaCount) => code == "ru" ? "Дельта заявок из архива FinInfo" : "Archived Order Count Delta",
            nameof(FinInfoReaderClosePrice) => code == "ru" ? "Цена закрытия из архива FinInfo" : "Archived Closing Price",
            nameof(FinInfoReaderChangePercent) => code == "ru" ? "Изменение цены в процентах из архива FinInfo" : "Archived Percentage Price Change",
            nameof(FinInfoReaderChange) => code == "ru" ? "Изменение цены из архива FinInfo" : "Archived Price Change",
            nameof(FinInfoReaderBuySqty) => code == "ru" ? "Объём заявок на покупку из архива FinInfo" : "Archived Buy Order Volume",
            nameof(FinInfoReaderBuyDeposit) => code == "ru" ? "Гарантийное обеспечение покупателя из архива FinInfo" : "Archived Buyer Margin",
            nameof(FinInfoReaderBidVolume) => code == "ru" ? "Объём по лучшей цене покупки из архива FinInfo" : "Archived Best Bid Size",
            nameof(QDelta) => code == "ru" ? "Разность объёмов заявок на продажу и покупку" : "Ask Minus Bid Volume in the Order Book",
            nameof(MaxQueueQty) => code == "ru" ? "Цена уровня с наибольшим объёмом заявок" : "Price of the Largest Order Book Level",
            nameof(TickVolumeDirection) => code == "ru" ? "Объём сделок по направлению" : "Directional Trade Volume",
            nameof(TradesCount) => code == "ru" ? "Число сделок за бар" : "Trades per Bar",
            nameof(TickCount) => code == "ru" ? "Число сделок по направлению" : "Trade Count by Direction",
            nameof(SellVolumeDelta) => code == "ru" ? "Отношение объёма продаж к объёму покупок" : "Sell/Buy Volume Ratio",
            nameof(BuyVolumeDelta) => code == "ru" ? "Отношение объёма покупок к объёму продаж" : "Buy/Sell Volume Ratio",
            nameof(HorizVolumes) => code == "ru" ? "Цена кластера с заданным объёмом" : "Volume Threshold Price",
            nameof(TotalBars) => code == "ru" ? "Всего баров" : "Total Bars",
            nameof(SessionMidPrice) => code == "ru" ? "Середина диапазона сессии" : "Session Range Midpoint",
            nameof(Pifagor) => code == "ru" ? "Цифровой корень" : "Digital Root",
            nameof(NWhiteBarsInARow) => code == "ru" ? "Бычьи свечи подряд" : "Consecutive Bullish Candles",
            nameof(PosLowPrice) => code == "ru" ? "Минимум позиции" : "Position Low",
            nameof(PosIsActive) => code == "ru" ? "Эта позиция активна? (1/0)" : "Is This Position Active? (1/0)",
            nameof(PosHighPrice) => code == "ru" ? "Максимум позиции" : "Position High",
            nameof(NoActivePosition) => code == "ru" ? "Нет активной позиции" : "No Active Position",
            nameof(BarExtremesTrailingStop) => code == "ru" ? "Стоп по экстремумам с шагом" : "Bar Extremes Trailing Stop",
            nameof(BollingerBandStop) => code == "ru" ? "Стоп по полосам Боллинджера" : "Bollinger Band Stop",
            nameof(SteppedStop) => code == "ru" ? "Ступенчатый стоп" : "Stepped Stop",
            nameof(PositionProfitPerContract) => code == "ru" ? "Прибыль на контракт" : "Profit per Contract",
            nameof(WilliamsZoneTrade) => code == "ru" ? "Зоны Вильямса по AO и AC" : "Williams AO and AC Zones",
            nameof(WilliamsPercentRZones) => code == "ru" ? "Зоны %R Вильямса" : "Williams %R Zones",
            nameof(WilliamsPercentR) => code == "ru" ? "Процентный диапазон Вильямса (%R)" : "Williams Percent Range (%R)",
            nameof(WilliamsAC) => code == "ru" ? "Осциллятор ускорения Вильямса" : "Accelerator Oscillator",
            nameof(WilliamsAccumulationDistribution) => code == "ru" ? "Накопление и распределение Вильямса" : "Williams Accumulation/Distribution",
            nameof(UltimateOscillator) => code == "ru" ? "Осциллятор Вильямса за три периода" : "Ultimate Oscillator",
            nameof(LagCompensatedStochastic) => code == "ru" ? "Стохастик с компенсацией запаздывания" : "Lag-Compensated Stochastic",
            nameof(EhlersStochRSI) => code == "ru" ? "Стохастический RSI Элерса" : "Ehlers Stochastic RSI",
            nameof(NoiseFilteredStochastic) => code == "ru" ? "Стохастик с фильтром шума" : "Noise-Filtered Stochastic",
            nameof(DiNapoliStochastic) => code == "ru" ? "Стохастик ДиНаполи" : "DiNapoli Stochastic",
            nameof(StochasticCyberCycle) => code == "ru" ? "Стохастик киберцикла" : "Stochastic Cyber Cycle",
            nameof(SeriesStochasticJMA) => code == "ru" ? "Стохастик ряда со сглаживанием JMA" : "Stochastic of a Series with JMA Smoothing",
            nameof(StochasticJMA) => code == "ru" ? "Стохастик со сглаживанием JMA" : "Stochastic with JMA Smoothing",
            nameof(SeriesSlowStochastic) => code == "ru" ? "Медленный стохастик ряда" : "Slow Stochastic of a Series",
            nameof(SlowStochastic) => code == "ru" ? "Медленный стохастик" : "Slow Stochastic",
            nameof(SeriesDoubleStochastic) => code == "ru" ? "Двойной стохастик ряда" : "Double Stochastic of a Series",
            nameof(DoubleStochastic) => code == "ru" ? "Двойной стохастик" : "Double Stochastic",
            nameof(DoubleSmoothedStochastic) => code == "ru" ? "Стохастик с двойным сглаживанием" : "Double Smoothed Stochastic",
            nameof(EMAInverseFisherRSI) => code == "ru" ? "Обратное преобразование Фишера для RSI с EMA" : "EMA Inverse Fisher RSI",
            nameof(T3RSI) => code == "ru" ? "RSI со сглаживанием T3" : "T3 RSI",
            nameof(SyntheticSmoothedRSI) => code == "ru" ? "Сглаженный синтетический RSI" : "Synthetic Smoothed RSI",
            nameof(SyntheticRSI) => code == "ru" ? "Синтетический RSI" : "Synthetic RSI",
            nameof(SVEIFT) => code == "ru" ? "Сглаженный RSI с обратным преобразованием Фишера" : "Smoothed Inverse Fisher RSI",
            nameof(StepRSICross) => code == "ru" ? "Пересечения ступенчатого RSI" : "Step RSI Crossovers",
            nameof(StepRSI) => code == "ru" ? "Ступенчатый RSI" : "Step RSI",
            nameof(InverseFisherRSI) => code == "ru" ? "Обратное преобразование Фишера для RSI" : "Inverse Fisher RSI",
            nameof(RSX) => code == "ru" ? "Сила движения цены (RSX)" : "Price momentum (RSX)",
            nameof(RSIFilter) => code == "ru" ? "Фильтр направления по RSI" : "RSI trend filter",
            nameof(RSIonEMA) => code == "ru" ? "Изменение EMA с весом RSI" : "RSI-weighted EMA change",
            nameof(RapidRSI) => code == "ru" ? "Быстрый RSI" : "Rapid RSI",
            nameof(LaguerreRSIvar) => code == "ru" ? "RSI Лагерра по паре ступеней" : "Laguerre RSI by stage pair",
            nameof(Laguerre) => code == "ru" ? "RSI Лагерра" : "Laguerre RSI",
            nameof(FigurelliRSI) => code == "ru" ? "RSI Фигурелли с переменным усилением" : "Figurelli RSI with Variable Gain",
            nameof(DynamicZoneRSI) => code == "ru" ? "RSI с фильтром T3 и динамическими границами" : "T3 RSI with Dynamic Bands",
            nameof(DigitalRSI) => code == "ru" ? "RSI с цифровым фильтром" : "Digitally Filtered RSI",
            nameof(RsiAdaptiveAverage) => code == "ru" ? "Средняя с адаптацией по RSI" : "RSI-Adaptive Moving Average",
            nameof(CenteredWilderRSI) => code == "ru" ? "RSI Уайлдера с центром в нуле" : "Zero-Centered Wilder RSI",
            nameof(ZeroLagMACD) => code == "ru" ? "MACD на DEMA" : "DEMA MACD",
            nameof(MacdRsiAdaptive) => code == "ru" ? "Адаптивная MACD по RSI" : "RSI Adaptive MACD",
            nameof(MACDHistoAdv) => code == "ru" ? "Гистограмма MACD на DEMA" : "DEMA MACD Histogram",
            nameof(MACDDemaDiNapoli) => code == "ru" ? "MACD ДиНаполи" : "DiNapoli MACD",
            nameof(LeaderMACD) => code == "ru" ? "Опережающая линия MACD" : "MACD Leader",
            nameof(DigitalMACD) => code == "ru" ? "Сигнальная линия цифровой MACD" : "Digital MACD Signal Line",
            nameof(WeightedClose) => code == "ru" ? "Взвешенная цена закрытия" : "Weighted Close",
            nameof(WATrend) => code == "ru" ? "Изменение MACD с учётом ширины полос" : "MACD Change Weighted by Band Width",
            nameof(vTrend) => code == "ru" ? "Середина ценового диапазона" : "Price Range Midpoint",
            nameof(Vortex) => code == "ru" ? "Индикатор Vortex" : "Vortex Indicator",
            nameof(VKWBandsIBS) => code == "ru" ? "Канал IBS" : "IBS Channel",
            nameof(VininImpulse) => code == "ru" ? "Импульс от цены открытия" : "Open-to-Close Momentum",
            nameof(VininI_WPR_FO) => code == "ru" ? "Williams %R с обратным преобразованием Фишера" : "Inverse Fisher Williams %R",
            nameof(VininCyberCycle) => code == "ru" ? "Киберцикл с обратным преобразованием Фишера" : "Inverse Fisher Cyber Cycle",
            nameof(VHF) => code == "ru" ? "Фильтр направленного движения (VHF)" : "Vertical Horizontal Filter (VHF)",
            nameof(TTMTrend) => code == "ru" ? "Свечи TTM Trend по EMA" : "TTM Trend Candles with EMA",
            nameof(TSIndicator) => code == "ru" ? "Сила тренда по ATR" : "Trend Strength in ATR Units",
            nameof(TSI) => code == "ru" ? "Среднее максимумов по интервалам" : "Average of Interval Highs",
            nameof(TrueSI) => code == "ru" ? "Индекс истинной силы (TSI)" : "True Strength Index (TSI)",
            nameof(TrendValue) => code == "ru" ? "Граница тренда Trend Value" : "Trend Value",
            nameof(TrendMagic) => code == "ru" ? "Линия TrendMagic" : "TrendMagic Line",
            nameof(AbsoluteChangeEMA) => code == "ru" ? "EMA абсолютного изменения" : "EMA of Absolute Changes",
            nameof(T3CCI) => code == "ru" ? "CCI со сглаживанием T3" : "T3 Smoothed CCI",
            nameof(StDevRatio) => code == "ru" ? "Отношение стандартных отклонений" : "Standard Deviation Ratio",
            nameof(StDevNrm) => code == "ru" ? "Нормированное стандартное отклонение" : "Normalized Standard Deviation",
            nameof(SSL) => code == "ru" ? "Активатор Ганна (SSL)" : "Gann HiLo Activator (SSL)",
            nameof(ShaffTrend) => code == "ru" ? "Цикл тренда Шаффа (STC)" : "Schaff Trend Cycle (STC)",
            nameof(SGMAR) => code == "ru" ? "Средние RSI и их разность (SGMAR)" : "RSI Averages and Spread (SGMAR)",
            nameof(Sadukey) => code == "ru" ? "Направление движения (Sadukey)" : "Sadukey Trend Direction",
            nameof(RWI) => code == "ru" ? "Индекс случайного блуждания (RWI)" : "Random Walk Index (RWI)",
            nameof(RVI) => code == "ru" ? "Индекс относительной силы движения (RVI)" : "Relative Vigor Index (RVI)",
            nameof(RSRank) => code == "ru" ? "Моментум в единицах ATR" : "Momentum in ATR Units",
            nameof(RSquared) => code == "ru" ? "Коэффициент детерминации (R²)" : "Coefficient of Determination (R²)",
            nameof(ROC) => code == "ru" ? "Темп изменения (ROC)" : "Rate of Change (ROC)",
            nameof(RMI) => code == "ru" ? "Индекс относительного импульса (RMI)" : "Relative Momentum Index (RMI)",
            nameof(RBCI) => code == "ru" ? "Индекс канала RBCI" : "Range Bound Channel Index (RBCI)",
            nameof(RAVI) => code == "ru" ? "Расхождение простых средних (RAVI)" : "Simple Moving Average Spread (RAVI)",
            nameof(QQE) => code == "ru" ? "Сглаженный RSI с сигнальной линией (QQE)" : "Smoothed RSI with Signal Line (QQE)",
            nameof(PVT) => code == "ru" ? "Тренд цены и объёма (PVT)" : "Price Volume Trend (PVT)",
            nameof(PPO) => code == "ru" ? "Процентный ценовой осциллятор (PPO)" : "Percentage Price Oscillator (PPO)",
            nameof(PFEv3) => code == "ru" ? "Фрактальная эффективность с EMA" : "Fractal Efficiency with EMA",
            nameof(PFEv2) => code == "ru" ? "Фрактальная эффективность с JMA" : "Fractal Efficiency with JMA",
            nameof(PFE) => code == "ru" ? "Направленность движения" : "Directional Efficiency",
            nameof(PCCI) => code == "ru" ? "PCCI по середине свечи" : "Bar Midpoint PCCI",
            nameof(PatternFinder) => code == "ru" ? "Свечные модели" : "Candlestick Patterns",
            nameof(OBV) => code == "ru" ? "Балансовый объём (OBV)" : "On-Balance Volume (OBV)",
            nameof(NRTRWATR) => code == "ru" ? "Уровень разворота по ATR (NRTR)" : "ATR Reversal Level (NRTR)",
            nameof(MomentumReg) => code == "ru" ? "Регуляризованный моментум" : "Regularized Momentum",
            nameof(MomentumAnchored) => code == "ru" ? "Моментум с опорной средней" : "Anchored Momentum",
            nameof(MFI_Williams_max) => code == "ru" ? "Индекс облегчения рынка Вильямса" : "Williams Market Facilitation Index",
            nameof(MARSICD) => code == "ru" ? "Прямой и обратный RSI (MARSICD)" : "Direct and Inverse RSI (MARSICD)",
            nameof(LeManTrend) => code == "ru" ? "Три диапазона (LeManTrend)" : "Three Ranges (LeManTrend)",
            nameof(LaguerreFilter) => code == "ru" ? "Фильтр Лагерра (LaguerreFilter)" : "Laguerre Filter (LaguerreFilter)",
            nameof(LaguerreCCI) => code == "ru" ? "CCI с фильтром Лагерра (LaguerreCCI)" : "Laguerre CCI (LaguerreCCI)",
            nameof(JFatlSpeed) => code == "ru" ? "Изменение линии JFatl (JFatlSpeed)" : "Change in JFatl (JFatlSpeed)",
            nameof(iVAR) => code == "ru" ? "Индекс вариации (iVAR)" : "Variation Index (iVAR)",
            nameof(IBS) => code == "ru" ? "Положение закрытия в свече (IBS)" : "Internal Bar Strength (IBS)",
            nameof(HLVolty) => code == "ru" ? "Размах свечей в процентах" : "High-Low Range (%)",
            nameof(ForceIndex) => code == "ru" ? "Индекс силы" : "Force Index",
            nameof(FisherRVI) => code == "ru" ? "Преобразование Фишера для RVI" : "Fisher RVI",
            nameof(FisherCyberCycle) => code == "ru" ? "Преобразование Фишера для киберцикла" : "Fisher Cyber Cycle",
            nameof(FisherYur4ik) => code == "ru" ? "Преобразование Фишера Yur4ik" : "Fisher Transform Yur4ik",
            nameof(FisherM11) => code == "ru" ? "Преобразование Фишера m11" : "Fisher Transform m11",
            nameof(FractalDimensionIndex) => code == "ru" ? "Индекс фрактальной размерности (FDI)" : "Fractal Dimension Index (FDI)",
            nameof(ElliottWaveOscillator) => code == "ru" ? "Волновой осциллятор Эллиотта (EWO)" : "Elliott Wave Oscillator (EWO)",
            nameof(Ergodic) => code == "ru" ? "Осциллятор Ergodic (шкала ±500)" : "Ergodic Oscillator (±500 scale)",
            nameof(DetrendedPriceOscillator) => code == "ru" ? "Ценовой осциллятор без тренда (DPO)" : "Detrended Price Oscillator (DPO)",
            nameof(DeMarker) => code == "ru" ? "Осциллятор Демарка (DeMarker)" : "DeMarker Oscillator",
            nameof(CrsOscillator) => code == "ru" ? "Осциллятор CRS" : "CRS Oscillator",
            nameof(ChoppyMarketIndex) => code == "ru" ? "Индекс направленности движения (CMI)" : "Choppy Market Index (CMI)",
            nameof(Camarilla) => code == "ru" ? "Уровни Камарилья" : "Camarilla Levels",
            nameof(AtrPercent) => code == "ru" ? "ATR в процентах от середины диапазона" : "ATR as a Percentage of the Bar Midpoint",
            nameof(CloseAboveLowAtr) => code == "ru" ? "От минимума до закрытия в % ATR" : "Low to Close as a Percentage of ATR",
            nameof(AtrRangePosition) => code == "ru" ? "Нормированный ATR" : "Min-Max Normalized ATR",
            nameof(Skewness) => code == "ru" ? "Асимметрия" : "Skewness",
            nameof(AdxBandWidth) => code == "ru" ? "ADX с учётом ширины полос Боллинджера" : "ADX Weighted by Bollinger Band Width",
            nameof(BodyATR) => code == "ru" ? "ATR по телам свечей" : "Body ATR",
            nameof(StandardErrorBands) => code == "ru" ? "Полосы стандартной ошибки" : "Standard Error Bands",
            nameof(StandardErrorBandWidth) => code == "ru" ? "Ширина полос стандартной ошибки" : "Standard Error Band Width",
            nameof(StarcBands) => code == "ru" ? "Полосы STARC" : "STARC Bands",
            nameof(PercentOffsetSma) => code == "ru" ? "SMA с процентным смещением" : "SMA with Percentage Offset",
            nameof(InverseFisherStochastic) => code == "ru" ? "Стохастик с обратным преобразованием Фишера" : "Inverse Fisher Stochastic",
            nameof(MovingAverageEnvelope) => code == "ru" ? "Конверт скользящей средней" : "Moving Average Envelope",
            nameof(BollingerBandWidth) => code == "ru" ? "Ширина полос Боллинджера" : "Bollinger BandWidth",
            nameof(HighLowBands) => code == "ru" ? "Канал по размаху свечей (BBand HL)" : "High-Low Bands (BBand HL)",
            nameof(BollingerBandsThreeInputs) => code == "ru" ? "Полосы Боллинджера с заданной средней" : "Bollinger Bands with an External Average",
            nameof(AccelerationBands) => code == "ru" ? "Полосы ускорения" : "Acceleration Bands",
            nameof(ErrorCorrectingEma) => code == "ru" ? "EMA с коррекцией ошибки (EC)" : "Error-Correcting EMA (EC)",
            nameof(XMaSlope) => code == "ru" ? "Наклон скользящей средней" : "Moving Average Slope",
            nameof(XMaChange) => code == "ru" ? "Фильтр изменений скользящей средней" : "Moving Average Change Filter",
            nameof(VolatilityMA) => code == "ru" ? "Скользящая средняя со сбросом периода по волатильности" : "Volatility Reset Moving Average",
            nameof(VaMA) => code == "ru" ? "EMA с поправкой на скорость и ускорение (vaMA)" : "Velocity and Acceleration Moving Average (vaMA)",
            nameof(UllMA) => code == "ru" ? "Скользящая средняя с малым запаздыванием (ULLMA)" : "Ultra Low Lag Moving Average (ULLMA)",
            nameof(TwoPoleButterworthFilter) => code == "ru" ? "Двухполюсный фильтр Баттерворта" : "Two-Pole Butterworth Filter",
            nameof(TripleSimpleMA) => code == "ru" ? "Тройная простая скользящая средняя" : "Triple Simple Moving Average",
            nameof(WindowTriangularMA) => code == "ru" ? "Треугольная средняя по длине окна" : "Triangular Moving Average by Window Length",
            nameof(TriangularMA) => code == "ru" ? "Треугольная скользящая средняя" : "Triangular Moving Average",
            nameof(ThreePoleSuperSmootherFilter) => code == "ru" ? "Трёхполюсный фильтр Элерса" : "Three-Pole Super Smoother Filter",
            nameof(ThreePoleButterworthFilter) => code == "ru" ? "Трёхполюсный фильтр Баттерворта" : "Three-Pole Butterworth Filter",
            nameof(ThirdGenerationMA) => code == "ru" ? "Скользящая средняя третьего поколения" : "Third Generation Moving Average",
            nameof(TillsonT3) => code == "ru" ? "T3 Тиллсона" : "Tillson T3",
            nameof(StepEma) => code == "ru" ? "Ступенчатая EMA" : "Step EMA",
            nameof(ReferenceTrendLine) => code == "ru" ? "Опорная линия тренда RFTL или RSTL" : "RFTL or RSTL Reference Trend Line",
            nameof(TrendLineMomentum) => code == "ru" ? "Импульс линии тренда FTLM или STLM" : "Fast or Slow Trend Line Momentum (FTLM or STLM)",
            nameof(CorrectedMA) => code == "ru" ? "Скользящая средняя с поправкой на разброс" : "Corrected Moving Average",
            nameof(CandleAverage) => code == "ru" ? "Баланс средних по максимумам" : "EMA Balance of Bar Highs",
            nameof(AMMA) => code == "ru" ? "Модифицированная скользящая средняя" : "Modified Moving Average",
            nameof(AMASlope) => code == "ru" ? "Наклон адаптивной средней" : "Adaptive Moving Average Slope",
            nameof(PearsonCorrelation) => code == "ru" ? "Корреляция Пирсона" : "Pearson Correlation",
            nameof(VariablePeriodSum) => code == "ru" ? "Сумма с переменным периодом" : "Variable-Period Sum",
            nameof(VariablePeriodStochK) => code == "ru" ? "Стохастик %K с переменным периодом" : "Variable-Period Stochastic %K",
            nameof(VariablePeriodStDev) => code == "ru" ? "Стандартное отклонение с переменным периодом" : "Variable-Period Standard Deviation",
            nameof(VariablePeriodRSI) => code == "ru" ? "RSI с переменным периодом" : "Variable-Period RSI",
            nameof(VariablePeriodMACD) => code == "ru" ? "MACD с переменными периодами" : "Variable-Period MACD",
            nameof(VariablePeriodEMA) => code == "ru" ? "EMA с переменным периодом" : "Variable-Period EMA",
            nameof(VariableBollingerUpper) => code == "ru" ? "Верхняя полоса Боллинджера с переменным периодом" : "Variable-Period Upper Bollinger Band",
            nameof(VariableBollingerLower) => code == "ru" ? "Нижняя полоса Боллинджера с переменным периодом" : "Variable-Period Lower Bollinger Band",
            nameof(VariablePeriodATR) => code == "ru" ? "ATR с переменным периодом" : "Variable-Period ATR",
            nameof(DailyCloseVWAP) => code == "ru" ? "Дневной VWAP по ценам закрытия" : "Daily VWAP Using Closing Prices",
            nameof(AMkAUp) => code == "ru" ? "Рост адаптивной средней" : "Adaptive Average Rise",
            nameof(AMkASignal) => code == "ru" ? "Направление адаптивной средней" : "Adaptive Average Direction",
            nameof(AMkADown) => code == "ru" ? "Снижение адаптивной средней" : "Adaptive Average Decline",
            nameof(AMkA) => code == "ru" ? "Адаптивная средняя со степенью сглаживания" : "Adaptive Average with Smoothing Exponent",
            nameof(IchimokuCloud) => code == "ru" ? "Чередование границ облака Ишимоку" : "Alternating Ichimoku Cloud Edges",
            nameof(SilverSen) => code == "ru" ? "Уровень в ценовом диапазоне" : "Price Range Level",
            nameof(TenKiHisto) => code == "ru" ? "Разность Тенкан и Киджун" : "Tenkan–Kijun Difference",
            nameof(CloudDn) => code == "ru" ? "Облако Ишимоку при А < Б" : "Ichimoku Cloud when A < B",
            nameof(CloudUp) => code == "ru" ? "Облако Ишимоку при А ≥ Б" : "Ichimoku Cloud when A ≥ B",
            nameof(SenkouB) => code == "ru" ? "Линия Сенкоу Б" : "Senkou Span B",
            nameof(SenkouA) => code == "ru" ? "Линия Сенкоу А" : "Senkou Span A",
            nameof(Chinkou) => code == "ru" ? "Линия Чикоу" : "Chikou Span",
            nameof(SuperTrend) => code == "ru" ? "Супертренд со взвешенным ATR" : "Supertrend with Weighted ATR",
            nameof(KBWidth) => code == "ru" ? "Ширина канала Кельтнера" : "Keltner Channel Width",
            nameof(KeltnerBands) => code == "ru" ? "Канал Кельтнера" : "Keltner Channels",
            nameof(GeometricMean) => code == "ru" ? "Геометрическое среднее" : "Geometric Mean",
            nameof(MovingMedian) => code == "ru" ? "Скользящая медиана" : "Moving Median",
            nameof(HullMA) => code == "ru" ? "Средняя Халла" : "Hull Moving Average",
            _ => null
        };
        if (caption is not null)
        {
            var diagram = type.CustomAttributes.Single(a => a.AttributeType.Name == "LocalizedHandlerNameAttribute");
            var helper = type.CustomAttributes.Single(a => a.AttributeType == typeof(HelperNameAttribute) &&
                a.NamedArguments.Any(p => p.MemberName == nameof(HelperNameAttribute.Language) &&
                    Equals(p.TypedValue.Value, language)));
            if (!Equals(diagram.ConstructorArguments[code == "ru" ? 1 : 0].Value, caption) ||
                !Equals(helper.ConstructorArguments[0].Value, caption) || Read(type.Name + ".Name") != caption)
                throw new Exception($"Incorrect {code} caption for {type.Name}");
        }
        if (type == typeof(HullMA) || type == typeof(MovingMedian) || type == typeof(GeometricMean) || type == typeof(KeltnerBands) || type == typeof(KBWidth) || type == typeof(SuperTrend) || type == typeof(Chinkou) || type == typeof(SenkouA) || type == typeof(SenkouB) || type == typeof(CloudUp) || type == typeof(CloudDn) || type == typeof(TenKiHisto) || type == typeof(SilverSen) || type == typeof(IchimokuCloud) || type == typeof(AMkA) || type == typeof(AMkADown) || type == typeof(AMkASignal) || type == typeof(AMkAUp) || type == typeof(DailyCloseVWAP) || type == typeof(VariablePeriodATR) || type == typeof(VariableBollingerLower) || type == typeof(VariableBollingerUpper) || type == typeof(VariablePeriodEMA) || type == typeof(VariablePeriodMACD) || type == typeof(VariablePeriodRSI) || type == typeof(VariablePeriodStDev) || type == typeof(VariablePeriodStochK) || type == typeof(VariablePeriodSum) || type == typeof(PearsonCorrelation) || type == typeof(FlatOscillator) || type == typeof(TwoFactorLinearRegression) || type == typeof(TwoPeriodDEMA) || type == typeof(ADXVMA) || type == typeof(AllAverages) || type == typeof(AMASlope) || type == typeof(AMMA) || type == typeof(CandleAverage) || type == typeof(CorrectedMA) || type == typeof(TrendAdaptiveMA) || type == typeof(DoubleSimpleMA) || type == typeof(EhlersLeading) || type == typeof(DoubleSmoothedEMA) || type == typeof(TrendAdjustedEMA) || type == typeof(AtrAdaptiveEMA) || type == typeof(ExponentialAverageSlope) || type == typeof(StDevAdaptiveEMA) || type == typeof(ElasticVolumeWeightedMA) || type == typeof(FastAdaptiveTrendLine) || type == typeof(AdaptiveTrendLine) || type == typeof(FirMovingAverage) || type == typeof(FractalAdaptiveSma) || type == typeof(FastTrendMomentum) || type == typeof(ReferenceTrendLine) || type == typeof(StepEma) || type == typeof(TillsonT3) || type == typeof(ThirdGenerationMA) || type == typeof(ThreePoleButterworthFilter) || type == typeof(RAVI) || type == typeof(QQE) || type == typeof(PVT) || type == typeof(PPO) || type == typeof(PFEv3) || type == typeof(PFEv2) || type == typeof(PFE) || type == typeof(RBCI) || type == typeof(PCCI) || type == typeof(PatternFinder) || type == typeof(OBV) || type == typeof(NRTRWATR) || type == typeof(MomentumReg) || type == typeof(MomentumAnchored) || type == typeof(MFI_Williams_max) || type == typeof(MARSICD) || type == typeof(LeManTrend) || type == typeof(LaguerreFilter) || type == typeof(LaguerreCCI) || type == typeof(JFatlSpeed) || type == typeof(iVAR) || type == typeof(IBS) || type == typeof(HLVolty) || type == typeof(ForceIndex) || type == typeof(FisherRVI) || type == typeof(FisherCyberCycle) || type == typeof(FisherYur4ik) || type == typeof(FisherM11) || type == typeof(FractalDimensionIndex) || type == typeof(ElliottWaveOscillator) || type == typeof(Ergodic) || type == typeof(DetrendedPriceOscillator) || type == typeof(DeMarker) || type == typeof(CrsOscillator) || type == typeof(ChoppyMarketIndex) || type == typeof(Camarilla) || type == typeof(AtrPercent) || type == typeof(CloseAboveLowAtr) || type == typeof(AtrRangePosition) || type == typeof(Skewness) || type == typeof(AdxBandWidth) || type == typeof(BodyATR) || type == typeof(StandardErrorBands) || type == typeof(StandardErrorBandWidth) || type == typeof(StarcBands) || type == typeof(PercentOffsetSma) || type == typeof(InverseFisherStochastic) || type == typeof(MovingAverageEnvelope) || type == typeof(BollingerBandWidth) || type == typeof(HighLowBands) || type == typeof(BollingerBandsThreeInputs) || type == typeof(AccelerationBands) || type == typeof(ErrorCorrectingEma) || type == typeof(XMaSlope) || type == typeof(XMaChange) || type == typeof(VolatilityMA) || type == typeof(VaMA) || type == typeof(UllMA) || type == typeof(TwoPoleButterworthFilter) || type == typeof(TripleSimpleMA) || type == typeof(WindowTriangularMA) || type == typeof(TriangularMA) || type == typeof(ThreePoleSuperSmootherFilter) || type == typeof(TrendLineMomentum) || type == typeof(GaussianFilter) || type == typeof(HoltWintersMA) || type == typeof(AcceleratedHullMA) || type == typeof(ILRS) || type == typeof(JFatl) || type == typeof(JMA) || type == typeof(JsMA) || type == typeof(LinearRegressionSlope) || type == typeof(MomentumDoubleSlope) || type == typeof(OpenToLwma) || type == typeof(SmaDeviation) || type == typeof(McGinleyDynamic) || type == typeof(NavelEma) || type == typeof(NavelSma) || type == typeof(NEMA) || type == typeof(NRMA) || type == typeof(OMA) || type == typeof(OptimalTrackingFilter))
        {
            foreach (System.Collections.DictionaryEntry entry in resources.GetResourceSet(CultureInfo.InvariantCulture, true, true)!)
            {
                string item = (string)entry.Key;
                if (!item.StartsWith(type.Name + ".", StringComparison.Ordinal)) continue;
                string value = resources.GetString(item, CultureInfo.InvariantCulture)!;
                bool cyrillic = value.Any(ch => ch is >= 'А' and <= 'я' or 'ё' or 'Ё');
                if (cyrillic != item.EndsWith(".ru", StringComparison.Ordinal))
                    throw new Exception($"Unexpected language in {item}");
            }
        }
        foreach (var field in new[] { "Name", "Formula", "Meaning", "Plot" })
            Read(type.Name + "." + field);
        foreach (var p in type.GetProperties().Where(p => p.IsDefined(typeof(HandlerParameter))))
        {
            string key = type.Name + "." + p.Name;
            CheckDescription(p, key);
            Read(key + ".Name");
            Read(key + ".Effect");
            parameters++;
        }

        if (type == typeof(AllAverages))
        {
            foreach (string field in new[] { "MaPeriod", "MaParam1" })
            foreach (string text in new[] { "Description", "Effect" })
                if (!Read($"AllAverages.{field}.{text}").Contains("VIDYA"))
                    throw new Exception($"Missing VIDYA help for {field}.{text} ({code})");
        }

        if (type == typeof(AllAverages))
        {
            foreach (string text in new[] { "Description", "Effect" })
            {
                string help = Read($"AllAverages.MaPeriod.{text}");
                if (!help.Contains("22") || !help.Contains(code == "ru" ? "Уайлдера" : "Wilder"))
                    throw new Exception($"Missing Wilder help for MaPeriod.{text} ({code})");
            }
        }

        // Details filters the native link attributes by the full lower-case locale.
        var links = type.GetCustomAttributes<HelperLinkAttribute>(false).ToList();
        if (links.Count != 2)
            throw new Exception($"Expected exactly one link per language on {type.Name}");
        var link = links.Single(a => a.Language == language);
        if (link.Link != $"https://www.tsverse.pro/{code}/showcase/strategies/59/?ref=4ab9f2-a1974b" ||
            link.Name != Read("TSVerse.Name"))
            throw new Exception($"Missing or incorrect {code} TSVerse link on {type.Name}");
    }
    Console.WriteLine($"{culture}: {handlers.Length} handlers, {parameters} parameters, {handlers.Length} TSVerse links OK");

    void CheckDescription(MemberInfo member, string key)
    {
        var expected = Read(key + ".Description");
        var desktop = member.GetCustomAttribute<DescriptionAttribute>()?.Description;
        var api = member.GetCustomAttributes<HelperDescriptionAttribute>().Single(a => a.Language == language);
        if (desktop != expected || api.Description != expected ||
            expected.Any(c => c is >= 'А' and <= 'я') != (code == "ru"))
            throw new Exception($"Incorrect {code} description for {key}: {desktop}");
    }

    string Read(string key)
    {
        string? Value(string suffix) => resources.GetString(key + suffix, CultureInfo.InvariantCulture);
        var localized = Value("." + code);
        if (string.IsNullOrWhiteSpace(localized) || Value("") != Value(".en"))
            throw new Exception($"Missing {code} text or inconsistent fallback for {key}");
        return localized;
    }
}
