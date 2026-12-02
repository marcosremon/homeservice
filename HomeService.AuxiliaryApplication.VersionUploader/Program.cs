using System.Diagnostics;
using System.Xml.Linq;

namespace HomeService.AuxiliaryApplication.VersionUploader
{
    public class Program
    {
        private const string _testProjectRelativePath = "HomeService.Service.UnitTests/HomeService.Service.UnitTests.csproj";
        private const string _testNamePrefix = "HomeService.Service.UnitTests.";
        private const string _trxFileName = "results.trx";
        private static readonly string _dockerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "docker", "homeservice");
        private static readonly string _buildLogPath = Path.Combine(Path.GetTempPath(), "homeservice-build.log");
        private static readonly string _testLogPath = Path.Combine(Path.GetTempPath(), "homeservice-tests.log");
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

            Console.WriteLine("🔨 [1/2] Compilando los tests...");
            Stopwatch stopwatch = Stopwatch.StartNew();

            // La salida de la compilacion va a su log; por consola solo los errores.
            if (!await _runProcess("dotnet", ["build", testProjectPath, "--nologo"], null, _testTimeout, _buildLogPath))
            {
                Console.WriteLine("❌ El proyecto de tests no compila:");

                foreach (string errorLine in File.ReadLines(_buildLogPath).Where(line => line.Contains(": error ")).Distinct().Take(20))
                    Console.WriteLine($"   {errorLine.Trim()}");

                Console.WriteLine($"📄 Salida completa de la compilacion: {_buildLogPath}");
                return false;
            }

            Console.WriteLine($"   compilado en {stopwatch.Elapsed.TotalSeconds:F1} s");

            // La salida de dotnet test (y todo lo que escriben por consola las clases
            // probadas) va a un log para no tapar el resumen; el resumen sale del .trx,
            // que es XML y no depende del idioma del sistema.
            string resultsDirectory = Path.Combine(Path.GetTempPath(), $"homeservice-tests-{Guid.NewGuid():N}");

            try
            {
                Console.WriteLine("🧪 [2/2] Ejecutando los tests...");
                stopwatch.Restart();

                // dotnet test sale con 0 solo si no falla ninguno; los omitidos no
                // cuentan como fallo.
                bool testsPassed = await _runProcess(
                    "dotnet",
                    ["test", testProjectPath, "--no-build", "--nologo",
                     "--logger", $"trx;LogFileName={_trxFileName}",
                     "--results-directory", resultsDirectory],
                    null,
                    _testTimeout,
                    _testLogPath);

                _printTestSummary(Path.Combine(resultsDirectory, _trxFileName), stopwatch.Elapsed);
                Console.WriteLine($"📄 Salida completa de los tests: {_testLogPath}");
                Console.WriteLine(testsPassed ? "✅ Todos los tests han pasado." : "❌ Hay tests que no pasan.");

                return testsPassed;
            }
            finally
            {
                if (Directory.Exists(resultsDirectory))
                    Directory.Delete(resultsDirectory, recursive: true);
            }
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

        #region _printTestSummary
        private static void _printTestSummary(string trxPath, TimeSpan elapsed)
        {
            try
            {
                if (!File.Exists(trxPath))
                {
                    Console.WriteLine("📊 No hay resultados de los tests.");
                    return;
                }

                XNamespace trx = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";
                XDocument document = XDocument.Load(trxPath);
                XElement? counters = document.Root?.Element(trx + "ResultSummary")?.Element(trx + "Counters");

                if (counters is null)
                {
                    Console.WriteLine("📊 El fichero de resultados no trae el resumen.");
                    return;
                }

                // Los omitidos no tienen contador propio: son los que no se ejecutaron.
                int total = _readCounter(counters, "total");
                int skipped = total - _readCounter(counters, "executed");

                Console.WriteLine($"📊 {_readCounter(counters, "passed")} superados, " +
                                  $"{_readCounter(counters, "failed")} fallidos, " +
                                  $"{skipped} omitidos " +
                                  $"de {total} en {elapsed.TotalSeconds:F1} s");

                IEnumerable<XElement> failedResults = document.Descendants(trx + "UnitTestResult")
                    .Where(result => (string?)result.Attribute("outcome") == "Failed");

                foreach (XElement failedResult in failedResults)
                {
                    string testName = ((string?)failedResult.Attribute("testName") ?? string.Empty).Replace(_testNamePrefix, string.Empty);
                    string message = failedResult.Descendants(trx + "Message").FirstOrDefault()?.Value ?? string.Empty;

                    Console.WriteLine($"   ❌ {testName}");
                    Console.WriteLine($"      {message.Split('\n')[0].Trim()}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"VersionUploader -> _printTestSummary -> {ex.Message}");
            }
        }
        #endregion

        #region _readCounter
        private static int _readCounter(XElement counters, string name) =>
            int.TryParse((string?)counters.Attribute(name), out int value) ? value : 0;
        #endregion

        #region _runProcess
        // Arranca el comando y devuelve si acabo con codigo 0. La salida va a esta
        // consola o, si se pasa logPath, a ese fichero. Si se pasa del tiempo, lo mata
        // con todos sus hijos.
        private static async Task<bool> _runProcess(string fileName, string[] arguments, string? workingDirectory, TimeSpan timeout, string? logPath = null)
        {
            string commandLine = $"{fileName} {string.Join(' ', arguments)}";

            try
            {
                ProcessStartInfo processStartInfo = new ProcessStartInfo(fileName)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = logPath is not null,
                    RedirectStandardError = logPath is not null,
                };

                foreach (string argument in arguments)
                    processStartInfo.ArgumentList.Add(argument);

                if (workingDirectory is not null)
                    processStartInfo.WorkingDirectory = workingDirectory;

                using StreamWriter? log = logPath is null ? null : new StreamWriter(logPath, append: false);
                Lock logLock = new Lock();

                using Process? process = Process.Start(processStartInfo);

                if (process is null)
                {
                    Console.WriteLine($"VersionUploader -> {commandLine} -> no se pudo arrancar");
                    return false;
                }

                if (log is not null)
                {
                    process.OutputDataReceived += (_, eventArgs) => _writeLogLine(log, logLock, eventArgs.Data);
                    process.ErrorDataReceived += (_, eventArgs) => _writeLogLine(log, logLock, eventArgs.Data);
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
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

                if (process.ExitCode != 0 && log is null)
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

        #region _writeLogLine
        // La salida estandar y la de error llegan en hilos distintos al mismo fichero.
        private static void _writeLogLine(StreamWriter log, Lock logLock, string? line)
        {
            if (line is null)
                return;

            // Si se mato el proceso por tiempo, pueden llegar lineas con el log ya
            // cerrado: se descartan en vez de tumbar el programa.
            try
            {
                lock (logLock)
                    log.WriteLine(line);
            }
            catch (ObjectDisposedException)
            {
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
