using Bytex.Backtest;
using Bytex.Core.Model;
using Bytex.Core.Model.Events;
using Bytex.Core.Model.Orders;
using Bytex.Backtest.Tests.Support;

namespace Bytex.Backtest.Tests;

// Why: a partly filled order is still working at a real venue: its remainder can fill, and it can be cancelled or
// changed. The simulator drops an order from its book on the first fill of any size (SimulatedExchange.OnFilled), so
// what is left of it can then be neither cancelled nor changed ("order not found at venue"). For a protective stop
// that only partly fills, that leaves the rest of the position with no stop the strategy can move or replace.
public sealed class PartialFillVenueTests
{
    [Fact(Skip = "BUG: #720 - the simulator forgets an order on its first partial fill")]
    public void A_partly_filled_order_can_still_be_cancelled()
    {
        using SimHarness sim = SimHarness.Spot();
        LimitOrder? order = null;
        sim.Quote(1000, 99.90m, 100.00m)
            .At(1500, s => order = s.Submit(s.Orders.Limit(sim.Id, OrderSide.Buy, sim.Qty(5m), sim.Px(99.50m))))
            .Trade(2000, 99.40m, size: 1m)
            .At(2500, s => s.Cancel(order!))
            .Quote(3000, 99.90m, 100.00m)
            .Run();

        Assert.Equal(sim.Qty(1m), order!.FilledQuantity);
        OrderCancelRejected? rejected = order.Events.OfType<OrderCancelRejected>().FirstOrDefault();
        Assert.True(rejected is null, $"cancel rejected: {rejected?.Reason}");
        Assert.Equal(OrderStatus.Canceled, order.Status);
    }

    [Fact(Skip = "BUG: #720 - the simulator forgets an order on its first partial fill")]
    public void A_partly_filled_order_can_still_be_changed()
    {
        using SimHarness sim = SimHarness.Spot();
        LimitOrder? order = null;
        sim.Quote(1000, 99.90m, 100.00m)
            .At(1500, s => order = s.Submit(s.Orders.Limit(sim.Id, OrderSide.Buy, sim.Qty(5m), sim.Px(99.50m))))
            .Trade(2000, 99.40m, size: 1m)
            .At(2500, s => s.Modify(order!, price: sim.Px(99.00m)))
            .Quote(3000, 99.90m, 100.00m)
            .Run();

        OrderModifyRejected? rejected = order!.Events.OfType<OrderModifyRejected>().FirstOrDefault();
        Assert.True(rejected is null, $"change rejected: {rejected?.Reason}");
        Assert.Equal(sim.Px(99.00m), order.Price);
    }
}
