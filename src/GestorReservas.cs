namespace SalaEventos;

public class GestorReservas
{
    public static List<Cliente> Clientes = new List<Cliente>();
    public static List<Sala> Salas = new List<Sala>();
    public static List<Reserva> Reservas = new List<Reserva>();
    public static int SiguienteId = 1;

    private const string TipoCorporativo = "CORPORATIVO";
    private const string TipoEstudiantil = "ESTUDIANTIL";
    private const string EstadoConfirmada = "CONFIRMADA";

    private readonly IReadOnlyDictionary<string, IFormatoComprobante> formatosComprobante;
    private readonly IFormatoComprobante formatoDesconocido = new FormatoDesconocido();
    private readonly List<IObservadorReserva> observadores = new List<IObservadorReserva>();

    public GestorReservas()
        : this(
            new IFormatoComprobante[]
            {
                FabricaDeFormatos.Crear("TEXTO"),
                FabricaDeFormatos.Crear("HTML"),
                FabricaDeFormatos.Crear("JSON"),
                FabricaDeFormatos.Crear("XML")
            },
            new IObservadorReserva[] { new ObservadorArchivoCsv(), new ObservadorComprobanteDisco() })
    {
    }

    public GestorReservas(IEnumerable<IFormatoComprobante> formatos)
        : this(formatos, new IObservadorReserva[] { new ObservadorArchivoCsv(), new ObservadorComprobanteDisco() })
    {
    }

    public GestorReservas(IEnumerable<IFormatoComprobante> formatos, IEnumerable<IObservadorReserva> observadoresIniciales)
    {
        formatosComprobante = formatos.ToDictionary(formato => formato.Clave, StringComparer.Ordinal);
        observadores.AddRange(observadoresIniciales);
    }

    public void Suscribir(IObservadorReserva observador) => observadores.Add(observador);

    private IFormatoComprobante ObtenerFormato(string formatoComprobante)
    {
        if (string.IsNullOrWhiteSpace(formatoComprobante))
        {
            return formatoDesconocido;
        }

        if (formatosComprobante.TryGetValue(formatoComprobante, out var formatoRegistrado))
        {
            return formatoRegistrado;
        }

        try
        {
            return FabricaDeFormatos.Crear(formatoComprobante);
        }
        catch (ArgumentException)
        {
            return formatoDesconocido;
        }
    }

    public void CargarDatosIniciales()
    {
        Clientes.Add(new Cliente { Id = 1, Nombre = "Ana Vargas", Tipo = "REGULAR", Correo = "ana@correo.cr" });
        Clientes.Add(new Cliente { Id = 2, Nombre = "Constructora del Este", Tipo = TipoCorporativo, Correo = "info@cde.cr" });
        Clientes.Add(new Cliente { Id = 3, Nombre = "Diego Mora", Tipo = TipoEstudiantil, Correo = "diego@correo.cr" });
        Clientes.Add(new Cliente { Id = 4, Nombre = "Hotel La Colina", Tipo = TipoCorporativo, Correo = "eventos@lacolina.cr" });

        Salas.Add(new Sala { Id = 1, Nombre = "Sala Pequena", Capacidad = 20, TarifaHora = 12000m });
        Salas.Add(new Sala { Id = 2, Nombre = "Sala Mediana", Capacidad = 60, TarifaHora = 28000m });
        Salas.Add(new Sala { Id = 3, Nombre = "Auditorio", Capacidad = 150, TarifaHora = 65000m });
    }

    public string CrearReserva(int clienteId, int salaId, DateTime fecha, int horaInicio, int horas,
                               bool conCatering, bool conProyector, string formatoComprobante)
    {
        Cliente cliente = Clientes.FirstOrDefault(c => c.Id == clienteId);
        if (cliente == null) return "ERROR: el cliente no existe";

        Sala sala = Salas.FirstOrDefault(s => s.Id == salaId);
        if (sala == null) return "ERROR: la sala no existe";

        string errorHorario = ValidarHorario(salaId, fecha, horaInicio, horas);
        if (errorHorario != null) return errorHorario;

        IPrecioReserva cadenaSubtotal = ConstruirCadenaSubtotal(cliente, sala, fecha, horas, conCatering, conProyector);
        decimal subtotal = cadenaSubtotal.Calcular();
        decimal total = new ImpuestoIva(cadenaSubtotal).Calcular();
        decimal impuesto = total - subtotal;

        Reserva reserva = new Reserva
        {
            Id = SiguienteId++,
            ClienteId = clienteId,
            SalaId = salaId,
            Fecha = fecha,
            HoraInicio = horaInicio,
            Horas = horas,
            ConCatering = conCatering,
            ConProyector = conProyector,
            Subtotal = Math.Round(subtotal, 2),
            Impuesto = Math.Round(impuesto, 2),
            Total = Math.Round(total, 2),
            Estado = EstadoConfirmada
        };
        Reservas.Add(reserva);

        IFormatoComprobante estrategiaFormato = ObtenerFormato(formatoComprobante);
        string comprobante = estrategiaFormato.GenerarComprobante(reserva, cliente, sala);
        string extension = estrategiaFormato.ObtenerExtension();

        foreach (IObservadorReserva observador in observadores)
        {
            observador.AlCrearReserva(reserva, comprobante, extension);
        }

        return comprobante;
    }

    private static string ValidarHorario(int salaId, DateTime fecha, int horaInicio, int horas)
    {
        if (horas < 1 || horas > 12) return "ERROR: las horas deben estar entre 1 y 12";
        if (horaInicio < 6 || horaInicio > 20) return "ERROR: hora de inicio fuera del horario";
        if (horaInicio + horas > 22) return "ERROR: la reserva se pasa del cierre";
        if (fecha < DateTime.Today) return "ERROR: no se reserva en el pasado";

        int finNueva = horaInicio + horas;
        bool hayChoque = Reservas.Any(r =>
            r.SalaId == salaId &&
            r.Fecha.Date == fecha.Date &&
            r.Estado == EstadoConfirmada &&
            horaInicio < (r.HoraInicio + r.Horas) &&
            r.HoraInicio < finNueva);

        return hayChoque ? "ERROR: la sala ya esta reservada en ese horario" : null;
    }

    private static IPrecioReserva ConstruirCadenaSubtotal(
        Cliente cliente, Sala sala, DateTime fecha, int horas, bool conCatering, bool conProyector)
    {
        IPrecioReserva precio = new PrecioBaseSala(sala, horas);
        precio = new DescuentoDuracion(precio, horas);
        precio = new DescuentoCliente(precio, cliente, sala, fecha, horas);
        precio = new CargoCatering(precio, conCatering, sala.Capacidad);
        precio = new CargoProyector(precio, conProyector, cliente.Tipo, horas);
        precio = new RecargoFinDeSemana(precio, fecha);
        precio = new RecargoFeriado(precio, fecha);
        return precio;
    }

    public string VistaPrevia(int clienteId, int salaId, string formatoComprobante)
    {
        Cliente cliente = Clientes.FirstOrDefault(c => c.Id == clienteId);
        Sala sala = Salas.FirstOrDefault(s => s.Id == salaId);
        if (cliente == null || sala == null) return "ERROR: datos incompletos";

        return ObtenerFormato(formatoComprobante).GenerarVistaPrevia(cliente, sala);
    }

    public string EnviarComprobante(int reservaId, string formatoComprobante)
    {
        Reserva reserva = Reservas.FirstOrDefault(r => r.Id == reservaId);
        if (reserva == null) return "ERROR: la reserva no existe";

        Cliente cliente = Clientes.FirstOrDefault(c => c.Id == reserva.ClienteId);
        string cuerpo = ObtenerFormato(formatoComprobante).GenerarCuerpoCorreo();
        return "Enviado a " + cliente.Correo + ": " + cuerpo;
    }

    public string ReporteDelDia(DateTime fecha, string formatoComprobante)
    {
        var delDia = Reservas.Where(r => r.Fecha.Date == fecha.Date && r.Estado == EstadoConfirmada).ToList();
        decimal totalDia = delDia.Sum(r => r.Total);
        return ObtenerFormato(formatoComprobante).GenerarReporte(fecha, delDia.Count, totalDia);
    }

    public string AnularReserva(int reservaId)
    {
        Reserva reserva = Reservas.FirstOrDefault(r => r.Id == reservaId);
        if (reserva == null) return "ERROR: la reserva no existe";

        reserva.Estado = "ANULADA";
        foreach (IObservadorReserva observador in observadores)
        {
            observador.AlAnularReserva(reserva);
        }
        return "Reserva " + reservaId + " anulada";
    }
}