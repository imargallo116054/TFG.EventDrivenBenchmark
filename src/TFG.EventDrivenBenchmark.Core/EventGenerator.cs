namespace TFG.EventDrivenBenchmark.Core;

public static class EventGenerator
{
    private static readonly string[] Products = ["Laptop", "Monitor", "Keyboard", "Mouse", "Headset", "Webcam", "SSD", "RAM"];

    public static IEnumerable<OrderCreatedEvent> GenerateOrders(int count)
    {
        for (int i = 0; i < count; i++)
        {
            yield return new OrderCreatedEvent
            {
                OrderId = Guid.NewGuid(),
                ProductName = Products[i % Products.Length],
                Quantity = (i % 10) + 1,
                TotalPrice = Math.Round((decimal)((i % 100 + 1) * 9.99), 2),
                CreatedAt = DateTime.UtcNow
            };
        }
    }
}
