using HomeService.Domain.Model.Entity;
using HomeService.Infraestructure.Persistence.Context;
using HomeService.Service.UnitTests.TestSetup;

namespace HomeService.Service.UnitTests.Repository
{
    // Una base InMemory por test. El repositorio trabaja con su propio contexto y el
    // test siembra y comprueba con otros sobre la misma base, como si fueran
    // peticiones distintas: asi se ve si de verdad se llamo a SaveChanges.
    //
    // InMemory no sirve para lo que depende de PostgreSQL: ExecuteUpdate
    // (ExpireRainStatus) y el tipo de las columnas de fecha.
    public abstract class RepositoryTestBase : IDisposable
    {
        private readonly string _databaseName = Guid.NewGuid().ToString();
        private readonly List<ApplicationDbContext> _contexts = [];

        #region NewContext
        protected ApplicationDbContext NewContext()
        {
            ApplicationDbContext context = TestDbContextFactory.Create(_databaseName);
            _contexts.Add(context);

            return context;
        }
        #endregion

        #region SeedDevice
        // Zona (si no existe) y dispositivo, que es lo que buscan todos los Patch.
        protected Device SeedDevice(string callout, string deviceName, string deviceType)
        {
            using ApplicationDbContext context = TestDbContextFactory.Create(_databaseName);

            HouseZone? houseZone = context.HouseZones.FirstOrDefault(h => h.Callout == callout);

            if (houseZone is null)
            {
                houseZone = new HouseZone { Callout = callout };
                context.HouseZones.Add(houseZone);
                context.SaveChanges();
            }

            Device device = new Device
            {
                HouseZoneId = houseZone.HouseZoneId,
                DeviceName = deviceName,
                DeviceType = deviceType,
                Model = "model-original",
                Manufacturer = "manufacturer-original",
                MacAddress = "AA:AA:AA:AA:AA:AA",
            };

            context.Devices.Add(device);
            context.SaveChanges();

            return device;
        }
        #endregion

        #region Seed
        protected TEntity Seed<TEntity>(TEntity entity) where TEntity : class
        {
            using ApplicationDbContext context = TestDbContextFactory.Create(_databaseName);

            context.Add(entity);
            context.SaveChanges();

            return entity;
        }
        #endregion

        #region AssertDatabaseDate
        // Las columnas de fecha son timestamp without time zone y Npgsql rechaza
        // escribir en ellas un DateTime con Kind Utc (ADR 0003). InMemory no lo
        // comprueba, asi que se mira a mano: GeneralUtils.UtcNow(), no DateTime.UtcNow.
        protected static void AssertDatabaseDate(DateTime value, DateTime from, DateTime to)
        {
            Assert.InRange(value, from, to);
            Assert.NotEqual(DateTimeKind.Utc, value.Kind);
        }
        #endregion

        #region Dispose
        public void Dispose()
        {
            foreach (ApplicationDbContext context in _contexts)
                context.Dispose();

            GC.SuppressFinalize(this);
        }
        #endregion
    }
}
