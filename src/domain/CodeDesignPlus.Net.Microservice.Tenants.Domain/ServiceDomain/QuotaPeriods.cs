using System.Globalization;
using NodaTime.Text;

namespace CodeDesignPlus.Net.Microservice.Tenants.Domain.ServiceDomain;

/// <summary>
/// En qué periodo vale cada cupo de la copropiedad: el de su licencia y el de cada paquete, con sus fechas.
/// </summary>
/// <remarks>
/// <para>
/// Los atributos efectivos (<see cref="EffectiveAttributes"/>) dicen cuánto suman hoy la licencia y los paquetes, pero no
/// desde cuándo ni hasta cuándo vale cada parte. Un micro que descuenta lo gastado necesita esas fechas: lo que se gastó de
/// un paquete no vuelve al cambiar de año, y al renovarlo empieza de nuevo.
/// </para>
/// <para>
/// Viaja en la foto y en la respuesta gRPC como dos clases de atributos de texto, con instantes ISO 8601 en UTC:
/// </para>
/// <list type="bullet">
/// <item><c>license_terms</c>: los periodos de doce meses de la licencia, <c>inicio/fin;inicio/fin</c>.</item>
/// <item><c>{atributo}_periods</c>, por cada atributo que un paquete suma: <c>inicio/fin=cantidad;…</c>, con los de los
/// paquetes y los de la licencia si ella también lo trae.</item>
/// </list>
/// <para>
/// Los leen <c>VirtualMeetingPeriods</c> de ms-assemblies y de ms-governance: el formato se cambia en los tres.
/// </para>
/// </remarks>
public static class QuotaPeriods
{
    /// <summary>
    /// La clave de los periodos de la licencia.
    /// </summary>
    public const string LicenseTermsKey = "license_terms";

    /// <summary>
    /// Lo que se añade a la clave de un atributo para nombrar sus periodos.
    /// </summary>
    public const string Suffix = "_periods";

    /// <summary>
    /// Un periodo en el que vale una cantidad de un atributo.
    /// </summary>
    /// <param name="Start">El inicio, incluido.</param>
    /// <param name="End">El fin, excluido.</param>
    /// <param name="Amount">La cantidad.</param>
    public sealed record Period(Instant Start, Instant End, long Amount);

    /// <summary>
    /// Los periodos de los cupos de la copropiedad, como atributos de texto.
    /// </summary>
    /// <param name="license">La licencia guardada.</param>
    /// <param name="packages">Los paquetes de la copropiedad.</param>
    /// <param name="zone">La zona de la copropiedad, en cuyo calendario se cuentan los doce meses; nula si no se conoce.</param>
    /// <param name="now">El instante.</param>
    /// <returns>Los atributos; vacío sin licencia.</returns>
    public static Dictionary<string, string> Publish(License? license, IReadOnlyCollection<TenantPackage> packages, DateTimeZone? zone, Instant now)
    {
        if (license is null)
        {
            return [];
        }

        var window = WindowStart(license, packages, zone, now);
        var terms = LicenseTerms(license, zone, window, now);
        var result = new Dictionary<string, string> { [LicenseTermsKey] = string.Join(';', terms.Select(Interval)) };

        // Sin la licencia pagada los paquetes no cuentan (EffectiveAttributes.Counting): tampoco sus periodos.
        if (now >= license.EndDate)
        {
            return result;
        }

        foreach (var key in packages.SelectMany(x => x.Attributes).Where(x => x.Combination == "Sum").Select(x => x.Key).Distinct(StringComparer.Ordinal))
        {
            var periods = OfPackages(packages, key).Where(x => x.End > window);

            if (TryAmount(license.Metadata.GetValueOrDefault(key), out var included))
            {
                periods = periods.Concat(terms.Select(x => new Period(x.Start, x.End, included)));
            }

            result[key + Suffix] = string.Join(';', periods.OrderBy(x => x.Start).ThenBy(x => x.End).Select(x => $"{Interval((x.Start, x.End))}={x.Amount.ToString(CultureInfo.InvariantCulture)}"));
        }

        return result;
    }

    /// <summary>
    /// Desde cuándo importa lo gastado para saber cuánto queda hoy.
    /// </summary>
    /// <remarks>
    /// Un periodo ya vencido que coincidió en el tiempo con uno vigente sigue haciendo falta: sin él, lo que se le descontó
    /// a él se le cargaría al vigente. Por eso se retrocede mientras haya periodos que se tocan, y los que no tocan a
    /// ninguno se descartan.
    /// </remarks>
    /// <param name="license">La licencia guardada.</param>
    /// <param name="packages">Los paquetes de la copropiedad.</param>
    /// <param name="zone">La zona de la copropiedad; nula si no se conoce.</param>
    /// <param name="now">El instante.</param>
    /// <returns>El instante más antiguo que importa.</returns>
    public static Instant WindowStart(License? license, IReadOnlyCollection<TenantPackage> packages, DateTimeZone? zone, Instant now)
    {
        var window = now;

        while (true)
        {
            var earliest = packages.Where(x => x.StartDate < window && x.EndDate > window).Select(x => x.StartDate).Append(window).Min();

            if (license is not null && license.StartDate < earliest)
            {
                // El periodo de la licencia que contiene ese instante: si la ventana ya empieza con uno, no retrocede.
                var start = zone is null ? license.StartDate : TermStart(license.StartDate, zone, TermIndex(license.StartDate, zone, earliest));

                earliest = Instant.Min(earliest, start);
            }

            if (earliest == window)
            {
                return window;
            }

            window = earliest;
        }
    }

    /// <summary>
    /// Los periodos en que vale un atributo que suman los paquetes.
    /// </summary>
    /// <remarks>
    /// Ampliar un paquete o recotizarlo al cambiar de licencia reemplaza su línea a mitad de periodo: sigue siendo el mismo
    /// paquete, así que conserva el inicio y con él lo ya gastado, hasta la fecha en que vencía. Si la línea nueva dura más,
    /// lo que se pagó de más es un periodo nuevo. Una renovación empieza donde termina la anterior, y por eso es otro periodo.
    /// </remarks>
    /// <param name="packages">Los paquetes de la copropiedad.</param>
    /// <param name="key">El atributo.</param>
    /// <returns>Los periodos.</returns>
    public static List<Period> OfPackages(IReadOnlyCollection<TenantPackage> packages, string key)
    {
        var lines = new Dictionary<Guid, List<Period>>();

        foreach (var package in packages.OrderBy(x => x.StartDate))
        {
            TryAmount(package.Attributes.FirstOrDefault(x => x.Key == key && x.Combination == "Sum")?.Value, out var amount);

            var periods = new List<Period>();
            var from = package.StartDate;

            if (package.ReplacesLineId is { } replaced && lines.TryGetValue(replaced, out var previous) && previous.Find(x => x.Start <= from && from < x.End) is { } current)
            {
                var end = Instant.Min(current.End, package.EndDate);

                periods.AddRange(previous.Where(x => x.End <= current.Start));
                periods.Add(amount > 0 ? new Period(current.Start, end, amount) : current with { End = from });

                from = end;
                lines.Remove(replaced);
            }

            if (amount > 0 && from < package.EndDate)
            {
                periods.Add(new Period(from, package.EndDate, amount));
            }

            lines[package.LineId] = periods;
        }

        return [.. lines.Values.SelectMany(x => x).Where(x => x.Start < x.End)];
    }

    /// <summary>
    /// Los periodos de doce meses de la licencia, desde la ventana hasta el siguiente al de hoy.
    /// </summary>
    /// <remarks>
    /// Se cuentan desde el inicio de la licencia, que se conserva al renovarla sin interrupción: con licencia anual son
    /// justo sus periodos pagados, y con mensual lo que trae para el año no vuelve a empezar cada mes. El siguiente va para
    /// que la foto siga siendo cierta en el instante en que cambia.
    /// </remarks>
    private static List<(Instant Start, Instant End)> LicenseTerms(License license, DateTimeZone? zone, Instant window, Instant now)
    {
        if (zone is null)
        {
            // Sin zona no hay calendario en el que contar meses, y no se supone ninguna: vale la vigencia entera.
            return license.StartDate < license.EndDate ? [(license.StartDate, license.EndDate)] : [];
        }

        var last = now < license.StartDate ? 0 : TermIndex(license.StartDate, zone, now) + 1;
        var first = window <= license.StartDate ? 0 : TermIndex(license.StartDate, zone, window);

        return [.. Enumerable.Range(first, last - first + 1).Select(x => (TermStart(license.StartDate, zone, x), TermStart(license.StartDate, zone, x + 1)))];
    }

    /// <summary>
    /// Cuál de los periodos de la licencia contiene un instante; el primero es el cero.
    /// </summary>
    private static int TermIndex(Instant start, DateTimeZone zone, Instant instant)
    {
        var index = Math.Max(0, instant.InZone(zone).Year - start.InZone(zone).Year);

        while (index > 0 && TermStart(start, zone, index) > instant)
        {
            index--;
        }

        return index;
    }

    // Como BillingPeriod de ms-licenses: años de calendario en la zona de la copropiedad, desde el mismo inicio.
    private static Instant TermStart(Instant start, DateTimeZone zone, int years) => years == 0
        ? start
        : start.InZone(zone).LocalDateTime.PlusYears(years).InZoneLeniently(zone).ToInstant();

    private static string Interval((Instant Start, Instant End) period) => $"{InstantPattern.ExtendedIso.Format(period.Start)}/{InstantPattern.ExtendedIso.Format(period.End)}";

    private static bool TryAmount(string? value, out long amount) => long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out amount) && amount > 0;
}
