namespace SalaEventos;

public interface IPrecioReserva
{
    decimal Calcular();
}

public sealed class PrecioBaseSala : IPrecioReserva
{
    private readonly Sala sala;
    private readonly int horas;

    public PrecioBaseSala(Sala sala, int horas)
    {
        this.sala = sala;
        this.horas = horas;
    }

    public decimal Calcular() => sala.TarifaHora * horas;
}

public abstract class DecoradorPrecioReserva : IPrecioReserva
{
    protected readonly IPrecioReserva interno;

    protected DecoradorPrecioReserva(IPrecioReserva interno)
    {
        this.interno = interno;
    }

    protected static decimal AplicarDescuento(decimal monto, decimal porcentaje) =>
        monto - (monto * porcentaje);

    public abstract decimal Calcular();
}

public sealed class DescuentoDuracion : DecoradorPrecioReserva
{
    private const decimal DescuentoOchoHoras = 0.15m;
    private const decimal DescuentoCuatroHoras = 0.10m;
    private readonly int horas;

    public DescuentoDuracion(IPrecioReserva interno, int horas) : base(interno)
    {
        this.horas = horas;
    }

    public override decimal Calcular()
    {
        decimal monto = interno.Calcular();
        if (horas >= 8) return AplicarDescuento(monto, DescuentoOchoHoras);
        if (horas >= 4) return AplicarDescuento(monto, DescuentoCuatroHoras);
        return monto;
    }
}

public sealed class DescuentoCliente : DecoradorPrecioReserva
{
    private const decimal DescuentoCorporativo = 0.12m;
    private const decimal DescuentoExtraCorporativo = 0.03m;
    private const decimal DescuentoEstudiantil = 0.20m;
    private const string TipoCorporativo = "CORPORATIVO";
    private const string TipoEstudiantil = "ESTUDIANTIL";

    private readonly Cliente cliente;
    private readonly Sala sala;
    private readonly DateTime fecha;
    private readonly int horas;

    public DescuentoCliente(IPrecioReserva interno, Cliente cliente, Sala sala, DateTime fecha, int horas)
        : base(interno)
    {
        this.cliente = cliente;
        this.sala = sala;
        this.fecha = fecha;
        this.horas = horas;
    }

    public override decimal Calcular()
    {
        decimal monto = interno.Calcular();

        if (cliente.Tipo == TipoCorporativo)
        {
            monto = AplicarDescuento(monto, DescuentoCorporativo);
            if (horas >= 8 && sala.Capacidad >= 100)
            {
                monto = AplicarDescuento(monto, DescuentoExtraCorporativo);
            }
            return monto;
        }

        if (cliente.Tipo == TipoEstudiantil &&
            horas >= 4 &&
            fecha.DayOfWeek != DayOfWeek.Saturday &&
            fecha.DayOfWeek != DayOfWeek.Sunday &&
            sala.Capacidad <= 30)
        {
            monto = AplicarDescuento(monto, DescuentoEstudiantil);
        }

        return monto;
    }
}

public sealed class CargoCatering : DecoradorPrecioReserva
{
    private readonly bool conCatering;
    private readonly int capacidadSala;

    public CargoCatering(IPrecioReserva interno, bool conCatering, int capacidadSala) : base(interno)
    {
        this.conCatering = conCatering;
        this.capacidadSala = capacidadSala;
    }

    public override decimal Calcular()
    {
        decimal monto = interno.Calcular();
        return conCatering ? monto + (8500m * capacidadSala) : monto;
    }
}

public sealed class CargoProyector : DecoradorPrecioReserva
{
    private const string TipoCorporativo = "CORPORATIVO";
    private readonly bool conProyector;
    private readonly string tipoCliente;
    private readonly int horas;

    public CargoProyector(IPrecioReserva interno, bool conProyector, string tipoCliente, int horas) : base(interno)
    {
        this.conProyector = conProyector;
        this.tipoCliente = tipoCliente;
        this.horas = horas;
    }

    public override decimal Calcular()
    {
        decimal monto = interno.Calcular();
        if (!conProyector) return monto;
        if (tipoCliente == TipoCorporativo && horas >= 4) return monto;
        return monto + 15000m;
    }
}

public sealed class RecargoFinDeSemana : DecoradorPrecioReserva
{
    private readonly DateTime fecha;

    public RecargoFinDeSemana(IPrecioReserva interno, DateTime fecha) : base(interno)
    {
        this.fecha = fecha;
    }

    public override decimal Calcular()
    {
        decimal monto = interno.Calcular();
        bool esFinDeSemana = fecha.DayOfWeek == DayOfWeek.Saturday || fecha.DayOfWeek == DayOfWeek.Sunday;
        return esFinDeSemana ? monto + (monto * 0.25m) : monto;
    }
}

public sealed class RecargoFeriado : DecoradorPrecioReserva
{
    private readonly DateTime fecha;

    public RecargoFeriado(IPrecioReserva interno, DateTime fecha) : base(interno)
    {
        this.fecha = fecha;
    }

    public override decimal Calcular()
    {
        decimal monto = interno.Calcular();
        bool esFeriado = (fecha.Month == 9 && fecha.Day == 15) ||
                         (fecha.Month == 12 && fecha.Day == 25) ||
                         (fecha.Month == 12 && fecha.Day == 1) ||
                         (fecha.Month == 1 && fecha.Day == 1);
        return esFeriado ? monto + (monto * 0.40m) : monto;
    }
}

public sealed class ImpuestoIva : DecoradorPrecioReserva
{
    private const decimal TasaIva = 0.13m;

    public ImpuestoIva(IPrecioReserva interno) : base(interno) { }

    public override decimal Calcular()
    {
        decimal subtotal = interno.Calcular();
        return subtotal + (subtotal * TasaIva);
    }
}