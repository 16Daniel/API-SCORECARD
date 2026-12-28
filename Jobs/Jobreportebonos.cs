using DashboardApi.Controllers;
using DashboardApi.Funciones;
using DashboardApi.ModelsBD2;
using DashboardApi.ModelsDashboard;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Quartz;

namespace DashboardApi.Jobs
{
    [DisallowConcurrentExecution]
    public class Jobreportebonos : IJob
    {
        private readonly IServiceScopeFactory _scopeFactory;

        public Jobreportebonos(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;
        }

        public async Task Execute(IJobExecutionContext context)
        {
            // Regitro de inicio de ejecución
            FileLogger.Log("Iniciando la ejecución del Job Jobreportebonos", "START");

            try
            {
                using (var scope = _scopeFactory.CreateScope())
                {
                    var dashboardContext = scope.ServiceProvider.GetRequiredService<DashboardContext>();
                    var fxBonos = scope.ServiceProvider.GetRequiredService<Funciones.FuncionesBonos>();
                    var _BD2context = scope.ServiceProvider.GetRequiredService<BD2Context>();

                    DateTime fechaAnterior = DateTime.Now.AddDays(-1).AddMonths(-1); 
                    string mesanterior = fechaAnterior.ToString("MM/yyyy");
                    var reportesAnteriores = dashboardContext.ReportesBonos.Where(x => x.Mes == fechaAnterior.Month && x.Año == fechaAnterior.Year && x.TransCola == true).ToList();

                    DateTime primerDiaA = new DateTime(fechaAnterior.Year, fechaAnterior.Month, 1);
                    DateTime ultimoDiaA = new DateTime(fechaAnterior.Year, fechaAnterior.Month, DateTime.DaysInMonth(fechaAnterior.Year, fechaAnterior.Month));

                    foreach (var reporte in reportesAnteriores)
                    {
                        
                        VentasModel alcancedeventas = await fxBonos.AlcanceDeVentas((int)reporte.Ids, mesanterior);
                        costoModel costossucursales = await fxBonos.getCosto(alcancedeventas);
                        VentasModel alcancedeventasSalon = await fxBonos.AlcanceDeVentasSalon((int)reporte.Ids, mesanterior);
                        PorcentajeBebidaModel porcentajeBeidas = await fxBonos.getPBebidas((int)reporte.Ids, primerDiaA, ultimoDiaA);
                        inicioAYCModel iniciohdb = await fxBonos.getInicioAYCHDB((int)reporte.Ids, primerDiaA, ultimoDiaA);
                        PdiferenciasModel diferenciasData = await fxBonos.getPDiferencias((int)reporte.Ids, primerDiaA, ultimoDiaA);
                        PmermasModel mermasdata = await fxBonos.getMermas((int)reporte.Ids, primerDiaA, ultimoDiaA, diferenciasData);
                        HitsdeVentasModel hitsventas = await fxBonos.getHitsData((int)reporte.Ids, primerDiaA, ultimoDiaA, alcancedeventasSalon.ventaTotal);
                        double porcentajeTareas = await fxBonos.getPorcentajeTareas((int)reporte.Ids, primerDiaA, ultimoDiaA);

                        ReporteBono obj = new ReporteBono()
                        {
                            alcanceDeVentas = alcancedeventas,
                            alcanceDeVentasSalon = alcancedeventasSalon,
                            costosSucursales = costossucursales,
                            pBebidas = porcentajeBeidas,
                            inicioayc = iniciohdb,
                            diferenciasData = diferenciasData,
                            mermasdata = mermasdata,
                            porcentajeTareas = porcentajeTareas,
                            hitsventa = hitsventas
                        };

                        reporte.Fecha = DateTime.Now;
                        reporte.Jdata = System.Text.Json.JsonSerializer.Serialize(obj);
                        reporte.TransCola = false;
                        dashboardContext.ReportesBonos.Update(reporte);

                        await dashboardContext.SaveChangesAsync();
                    }


                    DateTime fecha = DateTime.Now.AddDays(-1);
                    string mes = fecha.ToString("MM/yyyy");

                    var reporteshoy = dashboardContext.ReportesBonos
                        .Where(x => x.Fecha.HasValue && x.Fecha.Value.Date == DateTime.Now.Date)
                        .ToList();

                    List<int> arrsucursales = await fxBonos.getSucursales();
                    var sucursalesPendientes = arrsucursales
                        .Where(id => !reporteshoy.Any(reporte => reporte.Ids == id))
                        .ToList();

                    FileLogger.Log($"Sucursales encontradas: {arrsucursales.Count}. Pendientes por procesar: {sucursalesPendientes.Count}", "INFO");

                    if (sucursalesPendientes.Count > 0)
                    {
                        DateTime primerDia = new DateTime(fecha.Year, fecha.Month, 1);
                        DateTime ultimoDia = new DateTime(fecha.Year, fecha.Month, DateTime.DaysInMonth(fecha.Year, fecha.Month));

                        foreach (int ids in sucursalesPendientes)
                        {
                            var existeCola = await _BD2context.RemControlreplicacions.AnyAsync(x => x.Transcola >= 10 && x.Idfront == ids, context.CancellationToken);

                            if (existeCola)
                            {
                                FileLogger.Log($"Sucursal ID {ids} omitida porque tiene transacciones pendientes en la cola.", "WARNING");
                                continue;
                            }

                            var reporte = dashboardContext.ReportesBonos
                                .FirstOrDefault(x => x.Ids == ids && x.Mes == fecha.Date.Month && x.Año == fecha.Date.Year);

                            VentasModel alcancedeventas = await fxBonos.AlcanceDeVentas(ids, mes);
                            costoModel costossucursales = await fxBonos.getCosto(alcancedeventas);
                            VentasModel alcancedeventasSalon = await fxBonos.AlcanceDeVentasSalon(ids, mes);
                            PorcentajeBebidaModel porcentajeBeidas = await fxBonos.getPBebidas(ids, primerDia, ultimoDia);
                            inicioAYCModel iniciohdb = await fxBonos.getInicioAYCHDB(ids, primerDia, ultimoDia);
                            PdiferenciasModel diferenciasData = await fxBonos.getPDiferencias(ids, primerDia, ultimoDia);
                            PmermasModel mermasdata = await fxBonos.getMermas(ids, primerDia, ultimoDia, diferenciasData);
                            HitsdeVentasModel hitsventas = await fxBonos.getHitsData(ids, primerDia, ultimoDia, alcancedeventasSalon.ventaTotal);
                            double porcentajeTareas = await fxBonos.getPorcentajeTareas(ids, primerDia, ultimoDia);

                            ReporteBono obj = new ReporteBono()
                            {
                                alcanceDeVentas = alcancedeventas,
                                alcanceDeVentasSalon = alcancedeventasSalon,
                                costosSucursales = costossucursales,
                                pBebidas = porcentajeBeidas,
                                inicioayc = iniciohdb,
                                diferenciasData = diferenciasData,
                                mermasdata = mermasdata,
                                porcentajeTareas = porcentajeTareas,
                                hitsventa = hitsventas
                            };

                            if (reporte == null)
                            {
                                dashboardContext.ReportesBonos.Add(new ReportesBono()
                                {
                                    Mes = fecha.Date.Month,
                                    Año = fecha.Date.Year,
                                    Jdata = System.Text.Json.JsonSerializer.Serialize(obj),
                                    Ids = ids,
                                    Fecha = DateTime.Now,
                                    TransCola = existeCola
                                });
                            }
                            else
                            {
                                reporte.Fecha = DateTime.Now;
                                reporte.Jdata = System.Text.Json.JsonSerializer.Serialize(obj);
                                reporte.TransCola = existeCola;
                                dashboardContext.ReportesBonos.Update(reporte);
                            }

                            await dashboardContext.SaveChangesAsync();
                            FileLogger.Log($"Sucursal ID {ids} procesada y guardada correctamente.", "SUCCESS");
                        }


                        FileLogger.Log("Jobreportebonos ejecutado y finalizado exitosamente.", "END");
                    }
                    else
                    {
                        FileLogger.Log("No hay sucursales pendientes; el reporte del día ya fue procesado.", "END");
                    }

                    
                }
            }
            catch (Exception ex)
            {
                // Guarda el mensaje y todo el detalle de la excepción (StackTrace)
                FileLogger.Log($"Ocurrió un ERROR en el Job: {ex.Message} | StackTrace: {ex.StackTrace}", "ERROR");
            }
        }
    }
}