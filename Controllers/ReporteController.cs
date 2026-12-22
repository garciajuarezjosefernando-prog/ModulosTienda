using Microsoft.AspNetCore.Mvc;
using ModulosTienda.Models;
using MySql.Data.MySqlClient;

namespace ModulosTienda.Controllers
{
    public class ReporteController : Controller
    {
        private readonly IConfiguration _configuration;

        public ReporteController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public IActionResult ReporteClientes(DateTime? FechaDesde, DateTime? FechaHasta, string Cliente, string Usuario)
        {
            List<ReporteClienteVenta> lista = new List<ReporteClienteVenta>();

            // Al entrar por primera vez, mostrar la vista sin consultar la base de datos.
            // La consulta se ejecuta cuando el formulario envía los filtros al presionar Buscar.
            if (!FechaDesde.HasValue && !FechaHasta.HasValue &&
                string.IsNullOrWhiteSpace(Cliente) && string.IsNullOrWhiteSpace(Usuario))
            {
                return View(lista);
            }

            DateTime fechaDesde = (FechaDesde ?? DateTime.Today).Date;
            DateTime fechaHasta = (FechaHasta ?? fechaDesde).Date.AddDays(1);

            using (MySqlConnection conn = new MySqlConnection(_configuration.GetConnectionString("MySqlConnection")))
            {
                conn.Open();

                string query = @"
                    SELECT
                        V.idVenta AS FolioNota,
                        C.nombre AS Cliente,
                        V.usuario AS Usuario,
                        V.cantidadTotl AS ImporteVenta,
                        COALESCE(SUM(VD.precioVentas * (P.porComision / 100)), 0) AS Comision,
                        V.cantidadTotl - COALESCE(SUM(VD.precioVentas * (P.porComision / 100)), 0) AS ImporteNeto,
                        V.idVenta AS IdVenta
                    FROM ModuloTienda.Ventas V
                    INNER JOIN ModuloTienda.Clientes C ON C.idCliente = V.idCliente
                    LEFT JOIN ModuloTienda.VentaDetalle VD ON VD.idVenta = V.idVenta
                    LEFT JOIN ModuloTienda.Productos P ON P.producto = VD.producto
                    WHERE V.Estatus = 'PA'
                      AND V.FechaCierre >= @FechaDesde
                      AND V.FechaCierre < @FechaHasta
                ";

                if (!string.IsNullOrWhiteSpace(Cliente))
                    query += " AND C.nombre LIKE @Cliente ";

                if (!string.IsNullOrWhiteSpace(Usuario))
                    query += " AND V.usuario LIKE @Usuario ";

                query += " GROUP BY V.idVenta, C.nombre, V.usuario, V.cantidadTotl ORDER BY V.FechaCierre DESC ";

                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@FechaDesde", fechaDesde);
                    cmd.Parameters.AddWithValue("@FechaHasta", fechaHasta);

                    if (!string.IsNullOrWhiteSpace(Cliente))
                        cmd.Parameters.AddWithValue("@Cliente", "%" + Cliente.Trim() + "%");

                    if (!string.IsNullOrWhiteSpace(Usuario))
                        cmd.Parameters.AddWithValue("@Usuario", "%" + Usuario.Trim() + "%");

                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            lista.Add(new ReporteClienteVenta
                            {
                                FolioNota = Convert.ToInt32(reader["FolioNota"]),
                                Cliente = reader["Cliente"].ToString(),
                                Usuario = reader["Usuario"].ToString(),
                                ImporteVenta = Convert.ToDecimal(reader["ImporteVenta"]),
                                Comision = Convert.ToDecimal(reader["Comision"]),
                                ImporteNeto = Convert.ToDecimal(reader["ImporteNeto"]),
                                IdVenta = Convert.ToInt32(reader["IdVenta"])
                            });
                        }
                    }
                }
            }

            ViewBag.TotalVentas = lista.Sum(x => x.ImporteVenta);
            ViewBag.TotalComision = lista.Sum(x => x.Comision);
            ViewBag.TotalNeto = lista.Sum(x => x.ImporteNeto);

            ViewBag.DiagnosticoFechas = $"Desde: {fechaDesde:yyyy-MM-dd} | Hasta: {(FechaHasta ?? DateTime.Today):yyyy-MM-dd}";
            ViewBag.DiagnosticoRegistros = lista.Count;
            ViewBag.DiagnosticoCliente = Cliente ?? "(vacío)";
            ViewBag.DiagnosticoUsuario = Usuario ?? "(vacío)";

            return View(lista);
        }

        public IActionResult Reportes()
        {
            return View();
        }

        public IActionResult ReporteVentas(DateTime? fechaI, DateTime? fechaF, string buscar)
        {
            List<ConsultaProductoVenta> lista = new List<ConsultaProductoVenta>();

            if (fechaI == null && string.IsNullOrWhiteSpace(buscar))
            {
                TempData["MensajeReporteVentas"] =
                    "Debe capturar una fecha inicial o un producto.";
                return View(lista);
            }

            using (MySqlConnection conn = new MySqlConnection(_configuration.GetConnectionString("MySqlConnection")))
            {
                conn.Open();

                string query = @"SELECT
                                    VD.producto,
                                    P.descripcion,
                                    VD.idVenta,
                                    VD.precioVentas,
                                    (VD.precioVentas * (P.porComision/100)) AS Comision,
                                    (VD.precioVentas + (VD.precioVentas * (P.porComision/100))) AS ImporteNeto
                                FROM ModuloTienda.Ventas V
                                INNER JOIN ModuloTienda.VentaDetalle VD ON VD.idVenta = V.idVenta
                                INNER JOIN ModuloTienda.Productos P ON VD.producto = P.producto
                                WHERE V.Estatus = 'PA'";

                if (fechaI.HasValue)
                    query += " AND V.FechaCierre >= @fechaI ";

                if (fechaF.HasValue)
                    query += " AND V.FechaCierre < @fechaF ";
                else if (fechaI.HasValue)
                    query += " AND V.FechaCierre < CURDATE() + INTERVAL 1 DAY ";

                if (!string.IsNullOrEmpty(buscar))
                {
                    query += @" AND (P.producto LIKE @buscar OR P.descripcion LIKE @buscar) ";
                }

                query += " ORDER BY P.producto ";

                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    if (fechaI.HasValue)
                        cmd.Parameters.AddWithValue("@fechaI", fechaI.Value.Date);

                    if (fechaF.HasValue)
                        cmd.Parameters.AddWithValue("@fechaF", fechaF.Value.Date.AddDays(1));

                    if (!string.IsNullOrEmpty(buscar))
                        cmd.Parameters.AddWithValue("@buscar", "%" + buscar.Trim() + "%");

                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            lista.Add(new ConsultaProductoVenta
                            {
                                Producto = reader["producto"].ToString(),
                                Descripcion = reader["descripcion"].ToString(),
                                EnNota = Convert.ToInt32(reader["idVenta"]),
                                ImporteVenta = Convert.ToDecimal(reader["precioVentas"]),
                                Comision = Convert.ToDecimal(reader["Comision"]),
                                ImporteNeto = Convert.ToDecimal(reader["ImporteNeto"])
                            });
                        }
                    }
                }
            }

            return View(lista);
        }

        public IActionResult DetalleVenta(int idVenta)
        {
            List<DetalleVentaSTRUC> lista = new List<DetalleVentaSTRUC>();

            using (MySqlConnection conn = new MySqlConnection(_configuration.GetConnectionString("MySqlConnection")))
            {
                conn.Open();

                string query = @"
                    SELECT
                        VD.idVenta,
                        VD.producto,
                        P.descripcion,
                        VD.cantidad,
                        VD.precioVentas,
                        VD.total,
                        VD.usuarioVenta
                    FROM ModuloTienda.VentaDetalle VD
                    INNER JOIN ModuloTienda.Productos P ON VD.producto = P.producto
                    WHERE VD.idVenta = @idVenta";

                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@idVenta", idVenta);

                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            lista.Add(new DetalleVentaSTRUC
                            {
                                IdVenta = Convert.ToInt32(reader["idVenta"]),
                                Producto = reader["producto"].ToString(),
                                Descripcion = reader["descripcion"].ToString(),
                                Cantidad = Convert.ToInt32(reader["cantidad"]),
                                PrecioVenta = Convert.ToDecimal(reader["precioVentas"]),
                                Total = Convert.ToDecimal(reader["total"]),
                                UsuarioVenta = reader["usuarioVenta"].ToString()
                            });
                        }
                    }
                }
            }

            return View(lista);
        }

        public IActionResult DetalleCliente(int idVenta)
        {
            List<DetalleVentaSTRUC> lista = new List<DetalleVentaSTRUC>();

            using (MySqlConnection conn = new MySqlConnection(_configuration.GetConnectionString("MySqlConnection")))
            {
                conn.Open();

                string query = @"
                    SELECT
                        VD.idVenta,
                        VD.producto,
                        P.descripcion,
                        VD.cantidad,
                        VD.precioVentas,
                        VD.total,
                        VD.usuarioVenta
                    FROM ModuloTienda.VentaDetalle VD
                    INNER JOIN ModuloTienda.Productos P ON VD.producto = P.producto
                    WHERE VD.idVenta = @idVenta";

                using (MySqlCommand cmd = new MySqlCommand(query, conn))
                {
                    cmd.Parameters.AddWithValue("@idVenta", idVenta);

                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            lista.Add(new DetalleVentaSTRUC
                            {
                                IdVenta = Convert.ToInt32(reader["idVenta"]),
                                Producto = reader["producto"].ToString(),
                                Descripcion = reader["descripcion"].ToString(),
                                Cantidad = Convert.ToInt32(reader["cantidad"]),
                                PrecioVenta = Convert.ToDecimal(reader["precioVentas"]),
                                Total = Convert.ToDecimal(reader["total"]),
                                UsuarioVenta = reader["usuarioVenta"].ToString()
                            });
                        }
                    }
                }
            }

            ViewBag.IdVenta = idVenta;
            return View("DetalleCliente", lista);
        }
    }
}
