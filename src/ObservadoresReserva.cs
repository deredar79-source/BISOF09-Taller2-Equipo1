namespace SalaEventos;

public interface IObservadorReserva
{
    void AlCrearReserva(Reserva reserva, string comprobante, string extension);
    void AlAnularReserva(Reserva reserva);
}

public sealed class ObservadorArchivoCsv : IObservadorReserva
{
    private readonly string rutaArchivo;

    public ObservadorArchivoCsv(string rutaArchivo = "reservas.csv")
    {
        this.rutaArchivo = rutaArchivo;
    }

    public void AlCrearReserva(Reserva reserva, string comprobante, string extension)
    {
        string linea = reserva.Id + "," + reserva.ClienteId + "," + reserva.SalaId + "," +
                       reserva.Fecha.ToString("yyyy-MM-dd") + "," + reserva.HoraInicio + "," +
                       reserva.Horas + "," + reserva.Total + "," + reserva.Estado;
        File.AppendAllText(rutaArchivo, linea + Environment.NewLine);
    }

    public void AlAnularReserva(Reserva reserva)
    {
        File.AppendAllText(rutaArchivo, "ANULACION," + reserva.Id + Environment.NewLine);
    }
}

public sealed class ObservadorComprobanteDisco : IObservadorReserva
{
    private readonly string carpetaComprobantes;

    public ObservadorComprobanteDisco(string carpetaComprobantes = "comprobantes")
    {
        this.carpetaComprobantes = carpetaComprobantes;
    }

    public void AlCrearReserva(Reserva reserva, string comprobante, string extension)
    {
        if (!Directory.Exists(carpetaComprobantes))
        {
            Directory.CreateDirectory(carpetaComprobantes);
        }

        string ruta = Path.Combine(carpetaComprobantes, "reserva-" + reserva.Id + extension);
        File.WriteAllText(ruta, comprobante);
    }

    public void AlAnularReserva(Reserva reserva) { }
}