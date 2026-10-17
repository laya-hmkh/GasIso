using GasISO.Domain.Geometry;
using GasISO.Domain.Model;
using Xunit;

namespace GasISO.Domain.Tests;

/// <summary>
/// شمارش شیر در برآورد اتصالات: <b>فقط گره‌های شیرِ رسم‌شده</b>.
/// </summary>
/// <remarks>
/// <b>این قاعده یک بار عوض شد — دوباره برنگردانیدش.</b>
/// <para>
/// تا پیش از این، برآورد یک شیر به ازای <i>هر مصرف‌کننده</i> هم اضافه می‌کرد، با
/// این استدلال که هر مصرف‌کننده طبق ضوابط شیر قطع اختصاصی دارد و کاربر نباید
/// عددی را دستی بشمارد که از روی نقشه معلوم است.
/// </para>
/// <para>
/// <b>چرا برگشت:</b> فرضِ آن استدلال غلط بود. کاربران آن شیرهای قطع را
/// <b>خودشان روی نقشه می‌کشند</b> (گره‌ی <see cref="NodeKind.Valve"/> با علامت
/// پاپیون)، پس افزودن خودکارش دوباره‌شماری می‌کرد. کارفرما روی نقشه‌ای با
/// <b>۷ شیر رسم‌شده و ۵ مصرف‌کننده</b> عدد پیشنهادی <b>۱۲</b> گرفت و گزارش کرد
/// که باید ۷ باشد.
/// </para>
/// <para>
/// اگر روزی کسی خواست دوباره خودکارش کند، اول باید مطمئن شود کاربر آن شیرها را
/// روی نقشه نمی‌کشد — وگرنه همین باگ برمی‌گردد.
/// </para>
/// </remarks>
public class ConsumerValveTests
{
    /// <param name="valvePerConsumer">
    /// اگر درست باشد، پیش از هر مصرف‌کننده یک گره‌ی شیر گذاشته می‌شود — همان
    /// کاری که کاربر واقعاً روی نقشه می‌کند.
    /// </param>
    private static GasNetwork Build(int consumers, bool valvePerConsumer)
    {
        var net = new GasNetwork();
        var inlet = net.AddNode(new Node
        { Position = Point3.Origin, Kind = NodeKind.ServiceInlet, Tag = "R" });
        var meter = net.AddNode(new Node
        { Position = new Point3(0, 200, 0), Kind = NodeKind.Meter });
        net.AddPipe(inlet, meter);

        for (int i = 1; i <= consumers; i++)
        {
            var from = meter;

            if (valvePerConsumer)
            {
                var valve = net.AddNode(new Node
                { Position = new Point3(i * 300, 100, 0), Kind = NodeKind.Valve });
                net.AddPipe(meter, valve);
                from = valve;
            }

            var consumer = net.AddNode(new Node
            {
                Position = new Point3(i * 300, 200, 0),
                Kind = NodeKind.Consumer,
                Consumer = TestData.Consumer("GC")
            });
            net.AddPipe(from, consumer);
        }
        return net;
    }

    private static int Valves(GasNetwork net) =>
        FittingEstimator.Estimate(net)[FittingKind.Valve];

    /// <summary>مصرف‌کننده به‌خودی‌خود شیر نیست.</summary>
    [Fact]
    public void Consumers_AreNotCountedAsValves()
    {
        var net = Build(consumers: 3, valvePerConsumer: false);

        Assert.Equal(3, net.Nodes.Count(n => n.Kind == NodeKind.Consumer));
        Assert.Equal(0, Valves(net));
    }

    /// <summary>فقط شیرهایی شمرده می‌شوند که روی نقشه هستند.</summary>
    [Fact]
    public void OnlyDrawnValveNodes_AreCounted()
    {
        var net = Build(consumers: 3, valvePerConsumer: true);

        Assert.Equal(3, net.Nodes.Count(n => n.Kind == NodeKind.Valve));
        Assert.Equal(3, Valves(net));
    }

    /// <summary>
    /// همان نسبتی که کارفرما گزارش کرد: ۷ شیر رسم‌شده، ۵ مصرف‌کننده.
    /// عدد پیشنهادی باید ۷ باشد، نه ۱۲.
    /// </summary>
    [Fact]
    public void SevenValvesAndFiveConsumers_SuggestSeven()
    {
        var net = Build(consumers: 5, valvePerConsumer: true);

        // دو شیر اضافه‌ی مسیر اصلی، تا مجموع شیرهای رسم‌شده به ۷ برسد.
        var inlet = net.ServiceInlet!;
        for (int i = 0; i < 2; i++)
            net.AddPipe(inlet, net.AddNode(new Node
            { Position = new Point3(-100 * (i + 1), 0, 0), Kind = NodeKind.Valve }));

        Assert.Equal(7, net.Nodes.Count(n => n.Kind == NodeKind.Valve));
        Assert.Equal(5, net.Nodes.Count(n => n.Kind == NodeKind.Consumer));

        Assert.Equal(7, Valves(net));
    }

    [Fact]
    public void NetworkWithoutValves_SuggestsNone()
    {
        Assert.Equal(0, Valves(Build(consumers: 0, valvePerConsumer: false)));
    }
}
