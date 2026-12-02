using System.Diagnostics;

namespace HomeService.AuxiliaryApplication.VersionUploader
{
    public class Program
    {
        private const string _testProjectRelativePath = "HomeService.Service.UnitTests/HomeService.Service.UnitTests.csproj";
        private static readonly string _dockerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "docker", "homeservice");
        private static readonly TimeSpan _testTimeout = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan _dockerTimeout = TimeSpan.FromMinutes(30);

        #region Main
        // Main no puede devolver bool: escribe true/false y sale con 0 si todo ha ido
        // bien o con 1 si no, para poder encadenarlo en un script.
        public static async Task<int> Main()
        {
            bool testsPassed = await RunTests();
            bool deployed = false;

            if (testsPassed)
                deployed = await Deploy(_dockerPath);
            else
                Console.WriteLine("❌ Tests fallidos: no se actualiza HomeService.");

            Console.WriteLine(deployed ? "true" : "false");

            return deployed ? 0 : 1;
        }
        #endregion

        #region RunTests
        // Lanza dotnet test sobre el proyecto de tests, no sobre la solucion: compilar
        // la solucion recompilaria este mismo ejecutable mientras esta en marcha, y en
        // Windows eso falla por el fichero bloqueado.
        public static async Task<bool> RunTests()
        {
            string? testProjectPath = _findTestProject();

            if (testProjectPath is null)
            {
                Console.WriteLine($"VersionUploader -> RunTests -> no se encuentra {_testProjectRelativePath} subiendo desde {AppContext.BaseDirectory}");
                return false;
            }

            // dotnet test sale con 0 solo si compila y no falla ningun test; los
            // omitidos no cuentan como fallo.
            return await _runProcess("dotnet", ["test", testProjectPath], null, _testTimeout);
        }
        #endregion

        #region Deploy
        // Lo mismo que hacia el script (down y up --build), pero construyendo la imagen
        // antes de parar el contenedor: si la build falla, la API sigue levantada con
        // la version anterior en vez de quedarse caida.
        public static async Task<bool> Deploy(string dockerPath)
        {
            Console.WriteLine("🚀 Updating HomeService...");

            if (!Directory.Exists(dockerPath))
            {
                Console.WriteLine($"VersionUploader -> Deploy -> no existe {dockerPath}");
                return false;
            }

            Console.WriteLine("🐳 Rebuilding Docker container...");

            bool deployed =
                await _runProcess("docker", ["compose", "build"], dockerPath, _dockerTimeout) &&
                await _runProcess("docker", ["compose", "down"], dockerPath, _dockerTimeout) &&
                await _runProcess("docker", ["compose", "up", "-d"], dockerPath, _dockerTimeout);

            Console.WriteLine(deployed
                ? "✅ HomeService API updated successfully!"
                : "❌ Error al actualizar HomeService.");

            return deployed;
        }
        #endregion

        #region _runProcess
        // Arranca el comando con la salida en esta misma consola y devuelve si acabo
        // con codigo 0. Si se pasa del tiempo, lo mata con todos sus hijos.
        private static async Task<bool> _runProcess(string fileName, string[] arguments, string? workingDirectory, TimeSpan timeout)
        {
            string commandLine = $"{fileName} {string.Join(' ', arguments)}";

            try
            {
                ProcessStartInfo processStartInfo = new ProcessStartInfo(fileName) { UseShellExecute = false };

                foreach (string argument in arguments)
                    processStartInfo.ArgumentList.Add(argument);

                if (workingDirectory is not null)
                    processStartInfo.WorkingDirectory = workingDirectory;

                using Process? process = Process.Start(processStartInfo);

                if (process is null)
                {
                    Console.WriteLine($"VersionUploader -> {commandLine} -> no se pudo arrancar");
                    return false;
                }

                using CancellationTokenSource cancellationTokenSource = new CancellationTokenSource(timeout);

                try
                {
                    await process.WaitForExitAsync(cancellationTokenSource.Token);
                }
                catch (OperationCanceledException)
                {
                    process.Kill(entireProcessTree: true);
                    Console.WriteLine($"VersionUploader -> {commandLine} -> no termino en {timeout.TotalMinutes:F0} minutos");
                    return false;
                }

                if (process.ExitCode != 0)
                    Console.WriteLine($"VersionUploader -> {commandLine} -> salio con codigo {process.ExitCode}");

                return process.ExitCode == 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"VersionUploader -> {commandLine} -> {ex.Message}");
                return false;
            }
        }
        #endregion

        #region _findTestProject
        // Sube desde el binario hasta dar con la raiz del repositorio, igual que
        // Settings busca el .env.
        private static string? _findTestProject()
        {
            DirectoryInfo? directory = new DirectoryInfo(AppContext.BaseDirectory);

            while (directory is not null)
            {
                string candidate = Path.Combine(directory.FullName, _testProjectRelativePath);

                if (File.Exists(candidate))
                    return candidate;

                directory = directory.Parent;
            }

            return null;
        }
        #endregion
    }
}
