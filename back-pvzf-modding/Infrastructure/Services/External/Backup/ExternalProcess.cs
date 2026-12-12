using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using BoilerplateJWT.Infrastructure.Services.Application.Admin.Backups;

namespace BoilerplateJWT.Infrastructure.Services.External.Backup
{
    /// <summary>
    /// Processus outil (pg_dump, age) lancé sans shell : arguments passés un par un, secrets
    /// par l'environnement seulement (jamais sur la ligne de commande, lisible dans /proc).
    /// La sortie d'erreur est drainée en tâche de fond et bornée, pour qu'un outil bavard ne
    /// bloque jamais sur un tampon plein.
    /// </summary>
    internal sealed class ExternalProcess : IAsyncDisposable
    {
        private const int MaxErrorLength = 400;

        private readonly Process _process;
        private readonly string _name;
        private readonly Task<string> _stderr;

        private ExternalProcess(Process process, string name)
        {
            _process = process;
            _name = name;
            _stderr = DrainAsync(process.StandardError);
        }

        public Stream Input => _process.StandardInput.BaseStream;

        public Stream Output => _process.StandardOutput.BaseStream;

        public static ExternalProcess Start(
            string fileName,
            IEnumerable<string> arguments,
            bool redirectInput,
            IReadOnlyDictionary<string, string>? environment = null)
        {
            ProcessStartInfo info = new(fileName)
            {
                RedirectStandardInput = redirectInput,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (string argument in arguments)
                info.ArgumentList.Add(argument);
            if (environment != null)
            {
                foreach ((string key, string value) in environment)
                    info.Environment[key] = value;
            }

            string name = Path.GetFileName(fileName);
            try
            {
                Process process = Process.Start(info)
                    ?? throw new BackupException($"{name} n'a pas démarré.");
                return new ExternalProcess(process, name);
            }
            catch (Win32Exception ex)
            {
                throw new BackupException($"{name} introuvable ou non exécutable sur ce serveur.", ex);
            }
        }

        /// <summary>Ferme l'entrée standard : l'outil voit la fin du flux et termine.</summary>
        public void CloseInput() => _process.StandardInput.Close();

        /// <summary>Attend la fin ; un code non nul devient un <see cref="BackupException"/>.</summary>
        public async Task EnsureSuccessAsync(CancellationToken ct)
        {
            await _process.WaitForExitAsync(ct);
            if (_process.ExitCode != 0)
                throw new BackupException(await DescribeFailureAsync());
        }

        /// <summary>
        /// Vrai si l'outil sort en échec dans le délai donné : sert à expliquer un tube rompu,
        /// dont la vraie cause est la raison de l'outil, pas l'erreur d'écriture.
        /// </summary>
        public async Task<bool> FailsWithinAsync(TimeSpan timeout)
        {
            using CancellationTokenSource wait = new(timeout);
            try
            {
                await _process.WaitForExitAsync(wait.Token);
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            return _process.ExitCode != 0;
        }

        public async Task<string> DescribeFailureAsync()
        {
            string error = await _stderr;
            return string.IsNullOrEmpty(error)
                ? $"{_name} a échoué (code {_process.ExitCode})."
                : $"{_name} a échoué (code {_process.ExitCode}) : {error}";
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                if (!_process.HasExited)
                {
                    _process.Kill(entireProcessTree: true);
                    await _process.WaitForExitAsync();
                }
            }
            catch (InvalidOperationException)
            {
                // Déjà terminé entre le test et le kill.
            }
            _process.Dispose();
        }

        private static async Task<string> DrainAsync(StreamReader reader)
        {
            StringBuilder kept = new();
            char[] buffer = new char[1024];
            int read;
            while ((read = await reader.ReadAsync(buffer)) > 0)
            {
                int room = MaxErrorLength - kept.Length;
                if (room > 0)
                    kept.Append(buffer, 0, Math.Min(read, room));
            }
            return kept.ToString().ReplaceLineEndings(" ").Trim();
        }
    }
}
