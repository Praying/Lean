from AlgorithmImports import *
from QuantConnect.Brokerages.Binance import BinanceBrokerageFactory

class BtcLocal(QCAlgorithm):
    def initialize(self):
        self.set_time_zone(TimeZones.UTC)
        self.set_start_date(2024, 1, 1)
        self.set_end_date(2024, 1, 4)
        self.set_account_currency('USDT', 10000)
        self.set_brokerage_model(BrokerageName.BINANCE, AccountType.CASH)
        self.btc = self.add_crypto('BTCUSDT', Resolution.HOUR, Market.BINANCE, fill_forward=False).symbol
        self.set_benchmark(self.btc)
        self.debug(f'LOCAL_PLUGIN={BinanceBrokerageFactory().BrokerageType}')
        self.count = 0

    def on_data(self, data):
        if self.btc in data.bars:
            self.count += 1

    def on_end_of_algorithm(self):
        self.debug(f'BTCUSDT_BARS={self.count}')
        assert self.count == 96
