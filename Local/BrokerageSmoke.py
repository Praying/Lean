"""Offline LEAN integration check. No exchange clients, credentials or orders."""
from AlgorithmImports import *
from System.Reflection import Assembly


class BrokerageSmoke(QCAlgorithm):
    def initialize(self):
        self.set_start_date(2013, 10, 7)
        self.set_end_date(2013, 10, 7)
        self.add_equity('SPY', Resolution.MINUTE)

        composer = Composer.Instance
        handlers = {t.FullName for t in composer.GetExportedTypes[IDataQueueHandler]()}
        for name in ('Binance', 'Bybit', 'Coinbase', 'dYdX', 'Kraken', 'Oanda'):
            brokerage = f'QuantConnect.Brokerages.{name}.{name}Brokerage'
            factory = composer.GetExportedValueByTypeName[IBrokerageFactory](brokerage + 'Factory')
            assert factory.BrokerageType.FullName == brokerage, brokerage
            assert brokerage in handlers, brokerage
            # Force resolution of dependencies otherwise loaded on first exchange request.
            for reference in factory.BrokerageType.Assembly.GetReferencedAssemblies():
                Assembly.Load(reference)
            self.debug(f'BROKERAGE_OK={brokerage}')

        downloaders = {t.FullName for t in composer.GetExportedTypes[IDataDownloader]()}
        for downloader in ('QuantConnect.Brokerages.Bybit.ToolBox.BybitBrokerageDownloader',
                           'QuantConnect.ToolBox.KrakenDownloader.KrakenDataDownloader',
                           'QuantConnect.ToolBox.OandaDownloader.OandaDataDownloader',
                           'QuantConnect.DownloaderDataProvider.Launcher.Models.BrokerageDataDownloader'):
            assert downloader in downloaders, downloader
        self.debug('BROKERAGE_SMOKE_OK')
