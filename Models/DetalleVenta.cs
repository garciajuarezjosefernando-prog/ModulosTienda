namespace ModulosTienda.Models
{
    public class DetalleVenta
    {
        public string Producto { get; set; }

        public int Cantidad { get; set; }

        public decimal Total { get; set; }
        public decimal Precio { get; set; }
        public string? Formula { get; set; }
    }
    public class ReporteClienteVenta
    {
        public int FolioNota { get; set; }
        public string Cliente { get; set; } = string.Empty;
        public string Usuario { get; set; } = string.Empty;
        public decimal ImporteVenta { get; set; }
        public decimal Comision { get; set; }
        public decimal ImporteNeto { get; set; }
        public int IdVenta { get; set; }
    }
}