using SalaEventos;
using Xunit;

namespace SalaEventos.Pruebas;

public sealed class MockObservador : IObservadorReserva
{
    public List<Reserva> ReservasCreadas { get; } = new();
    public List<Reserva> ReservasAnuladas { get; } = new();
    public string UltimoComprobante { get; private set; } = string.Empty;
    public string UltimaExtension { get; private set; } = string.Empty;

    public void AlCrearReserva(Reserva reserva, string comprobante, string extension)
    {
        ReservasCreadas.Add(reserva);
        UltimoComprobante = comprobante;
        UltimaExtension = extension;
    }

    public void AlAnularReserva(Reserva reserva)
    {
        ReservasAnuladas.Add(reserva);
    }
}

public class SalaEventosTests
{
    private static GestorReservas CrearGestorLimpio(MockObservador mockObservador)
    {
        GestorReservas.Clientes.Clear();
        GestorReservas.Salas.Clear();
        GestorReservas.Reservas.Clear();
        GestorReservas.SiguienteId = 1;

        var formatos = new IFormatoComprobante[]
        {
            new FormatoTexto(),
            new FormatoHtml(),
            new FormatoJson(),
            new FormatoXml()
        };

        var gestor = new GestorReservas(formatos, new IObservadorReserva[] { mockObservador });
        gestor.CargarDatosIniciales();
        return gestor;
    }

    private static DateTime ProximoDiaDeSemana(DayOfWeek dia)
    {
        int dias = 1 + ((int)dia - (int)DateTime.Today.DayOfWeek - 1 + 7) % 7;
        return DateTime.Today.AddDays(dias);
    }

    [Theory]
    [InlineData("TEXTO", "COMPROBANTE DE RESERVA #1")]
    [InlineData("HTML", "<div class='comprobante'><h1>Reserva #1</h1>")]
    [InlineData("JSON", "\"cliente\":\"Ana Vargas\"")]
    [InlineData("XML", "<comprobante><id>1</id>")]
    public void Strategy_GeneraComprobanteEnElFormatoSolicitado(string claveFormato, string fragmentoEsperado)
    {
        var mock = new MockObservador();
        var gestor = CrearGestorLimpio(mock);
        DateTime martes = ProximoDiaDeSemana(DayOfWeek.Tuesday);

        string resultado = gestor.CrearReserva(1, 1, martes, 9, 2, false, false, claveFormato);

        Assert.Contains(fragmentoEsperado, resultado);
    }

    [Fact]
    public void Strategy_FormatoDesconocido_DevuelveMensajeDeError()
    {
        var mock = new MockObservador();
        var gestor = CrearGestorLimpio(mock);
        DateTime martes = ProximoDiaDeSemana(DayOfWeek.Tuesday);

        string resultado = gestor.CrearReserva(1, 1, martes, 9, 2, false, false, "PDF");

        Assert.Equal("ERROR: formato de comprobante desconocido", resultado);
    }

    [Fact]
    public void Decorator_CalculaPrecioBaseSinDescuentosNiCargos()
    {
        var sala = new Sala { Id = 1, Nombre = "Sala Pequena", Capacidad = 20, TarifaHora = 12000m };
        var cliente = new Cliente { Id = 1, Nombre = "Ana Vargas", Tipo = "REGULAR", Correo = "ana@correo.cr" };
        DateTime martes = ProximoDiaDeSemana(DayOfWeek.Tuesday);

        IPrecioReserva precio = new PrecioBaseSala(sala, 2);
        precio = new DescuentoDuracion(precio, 2);
        precio = new DescuentoCliente(precio, cliente, sala, martes, 2);
        precio = new CargoCatering(precio, false, sala.Capacidad);
        precio = new CargoProyector(precio, false, cliente.Tipo, 2);
        precio = new RecargoFinDeSemana(precio, martes);
        precio = new RecargoFeriado(precio, martes);
        decimal total = new ImpuestoIva(precio).Calcular();

        Assert.Equal(27120.00m, Math.Round(total, 2));
    }

    [Fact]
    public void Decorator_AplicaDescuentoCorporativoYCateringYProyectorGratis()
    {
        var sala = new Sala { Id = 3, Nombre = "Auditorio", Capacidad = 150, TarifaHora = 65000m };
        var cliente = new Cliente { Id = 2, Nombre = "Constructora del Este", Tipo = "CORPORATIVO", Correo = "info@cde.cr" };
        DateTime martes = ProximoDiaDeSemana(DayOfWeek.Tuesday);

        IPrecioReserva precio = new PrecioBaseSala(sala, 8);
        precio = new DescuentoDuracion(precio, 8);
        precio = new DescuentoCliente(precio, cliente, sala, martes, 8);
        precio = new CargoCatering(precio, true, sala.Capacidad);
        precio = new CargoProyector(precio, true, cliente.Tipo, 8);
        precio = new RecargoFinDeSemana(precio, martes);
        precio = new RecargoFeriado(precio, martes);
        decimal total = new ImpuestoIva(precio).Calcular();

        Assert.Equal(1867089.06m, Math.Round(total, 2));
    }

    [Fact]
    public void Decorator_AplicaDescuentoEstudiantilEnDiaHabilYSalaPequena()
    {
        var sala = new Sala { Id = 1, Nombre = "Sala Pequena", Capacidad = 20, TarifaHora = 12000m };
        var cliente = new Cliente { Id = 3, Nombre = "Diego Mora", Tipo = "ESTUDIANTIL", Correo = "diego@correo.cr" };
        DateTime miercoles = ProximoDiaDeSemana(DayOfWeek.Wednesday);

        IPrecioReserva precio = new PrecioBaseSala(sala, 4);
        precio = new DescuentoDuracion(precio, 4);
        precio = new DescuentoCliente(precio, cliente, sala, miercoles, 4);
        decimal total = new ImpuestoIva(precio).Calcular();

        Assert.Equal(39052.80m, Math.Round(total, 2));
    }

    [Fact]
    public void Observer_NotificaAlCrearYAnularReserva()
    {
        var mock = new MockObservador();
        var gestor = CrearGestorLimpio(mock);
        DateTime martes = ProximoDiaDeSemana(DayOfWeek.Tuesday);

        gestor.CrearReserva(1, 1, martes, 9, 2, false, false, "XML");

        Assert.Single(mock.ReservasCreadas);
        Assert.Equal(".xml", mock.UltimaExtension);

        string respuestaAnulacion = gestor.AnularReserva(1);

        Assert.Equal("Reserva 1 anulada", respuestaAnulacion);
        Assert.Single(mock.ReservasAnuladas);
        Assert.Equal("ANULADA", mock.ReservasAnuladas[0].Estado);
    }

    [Fact]
    public void Observer_NoNotificaSiFallaValidacionDeChoque()
    {
        var mock = new MockObservador();
        var gestor = CrearGestorLimpio(mock);
        DateTime martes = ProximoDiaDeSemana(DayOfWeek.Tuesday);

        gestor.CrearReserva(1, 1, martes, 9, 3, false, false, "TEXTO");
        string rechazo = gestor.CrearReserva(2, 1, martes, 10, 2, false, false, "TEXTO");

        Assert.Equal("ERROR: la sala ya esta reservada en ese horario", rechazo);
        Assert.Single(mock.ReservasCreadas);
    }

    [Fact]
    public void Factory_TextoValido_DevuelveFormatoTexto()
    {
        // Arrange
        string tipoFormato = "TEXTO";

        // Act
        IFormatoComprobante formato = FabricaDeFormatos.Crear(tipoFormato);

        // Assert
        Assert.IsType<FormatoTexto>(formato);
    }

    [Fact]
    public void Factory_XmlValido_DevuelveFormatoXml()
    {
        // Arrange
        string tipoFormato = "XML";

        // Act
        IFormatoComprobante formato = FabricaDeFormatos.Crear(tipoFormato);

        // Assert
        Assert.IsType<FormatoXml>(formato);
    }

    [Fact]
    public void Factory_TextoDesconocido_LanzaArgumentException()
    {
        // Arrange
        string tipoFormato = "PDF";

        // Act & Assert
        Assert.Throws<ArgumentException>(() => FabricaDeFormatos.Crear(tipoFormato));
    }

    [Fact]
    public void Validacion_HoraInicioFueraDeHorario_DevuelveMensajeDeError()
    {
        // Arrange
        var mock = new MockObservador();
        var gestor = CrearGestorLimpio(mock);
        DateTime martes = ProximoDiaDeSemana(DayOfWeek.Tuesday);

        // Act
        string resultado = gestor.CrearReserva(1, 1, martes, 21, 1, false, false, "TEXTO");

        // Assert
        Assert.Equal("ERROR: hora de inicio fuera del horario", resultado);
    }

    [Fact]
    public void Validacion_SalaOcupadaEnMismoHorario_DevuelveMensajeDeError()
    {
        // Arrange
        var mock = new MockObservador();
        var gestor = CrearGestorLimpio(mock);
        DateTime martes = ProximoDiaDeSemana(DayOfWeek.Tuesday);
        gestor.CrearReserva(1, 1, martes, 9, 3, false, false, "TEXTO");

        // Act
        string resultado = gestor.CrearReserva(2, 1, martes, 10, 2, false, false, "TEXTO");

        // Assert
        Assert.Equal("ERROR: la sala ya esta reservada en ese horario", resultado);
    }
}