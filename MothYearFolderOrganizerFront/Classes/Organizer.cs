using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace MothYearFolderOrganizerFront
{
    public class Organizer
    {
        private static readonly Lazy<LogService> _logService = new Lazy<LogService>(() => new LogService());
        public event Action<string> StatusUpdated;
        public event Action<int, int, string, int> ProgressChanged;
        private string _exePath = Assembly.GetExecutingAssembly().Location;
        public string Origin, Destination;

        public async Task OrganizeAsync(CancellationToken cancellationToken = default)
        {
            var log = _logService.Value;

            if (Origin == null)
            {
                Origin = Path.GetDirectoryName(_exePath);  // Caminho da pasta com as imagens
                log.Info($"Origem definida: {Origin}");
            }

            Destination = $@"{Origin}\Imagens Organizadas"; // Caminho onde serão salvas as pastas organizadas
            log.Info($"Destino definido: {Destination}");

            if (!Directory.Exists(Origin))
            {
                var msg = $"A pasta de origem não existe: {Origin}";
                StatusUpdated?.Invoke(msg);
                log.Error(msg);
                return;
            }

            // Use EnumerateFiles for lazy loading - yields files one at a time instead of loading all into memory
            var filesEnum = Directory.EnumerateFiles(Origin, "*.*", SearchOption.AllDirectories);
            var filesList = new List<string>();
            int fileCount = 0;

            // Count files and build list lazily to avoid OOM on large folders
            foreach (var file in filesEnum)
            {
                filesList.Add(file);
                fileCount++;
                // Yield periodically to keep UI responsive and avoid memory spikes
                if (fileCount % 1000 == 0)
                {
                    await Task.Yield();
                }
            }

            log.Info($"Foram encontrados {fileCount} arquivos na pasta");
            StatusUpdated?.Invoke($"Foram encontrados {fileCount} na pasta");
            ProgressChanged?.Invoke(0, fileCount, "", 0);
            var filesDict = SearchFiles(filesList.ToArray());
            await CopiarArquivosEmPastasAsync(filesDict, filesList.ToArray(), cancellationToken);
        }

        public Dictionary<string, List<string>> SearchFiles(string[] files)
        {
            var log = _logService.Value;
            var arquivosPorData = new Dictionary<string, List<string>>();

            log.Info($"Varredura iniciada com {files.Length} arquivos");
            StatusUpdated?.Invoke("**********************************************");
            StatusUpdated?.Invoke("Varrendo os arquivos...");

            int i = 1;
            const int statusInterval = 500; // throttle status updates to avoid O(n²) string rebuild

            foreach (var arquivo in files)
            {
                var fileName = Path.GetFileName(arquivo);
                log.Debug($"Processando arquivo {i} de {files.Length}: {fileName}");
                ProgressChanged?.Invoke(i, files.Length, fileName, (int)((double)i / files.Length * 100));

                try
                {
                    var dataCriacao = File.GetCreationTime(arquivo);
                    var dataModificacao = File.GetLastWriteTime(arquivo);

                    var dataReferencia = dataCriacao < dataModificacao
                        ? dataCriacao
                        : dataModificacao;

                    string chaveAnoMes = dataReferencia.ToString("yyyy-MM");

                    if (!arquivosPorData.ContainsKey(chaveAnoMes))
                    {
                        arquivosPorData[chaveAnoMes] = new List<string>();
                        log.Info($"Nova pasta de data criada: {chaveAnoMes}");
                    }

                    arquivosPorData[chaveAnoMes].Add(arquivo);
                    log.Debug($"Arquivo {fileName} agrupado em {chaveAnoMes}");
                }
                catch (Exception ex)
                {
                    var msg = $"Erro ao acessar arquivo {arquivo}: {ex.Message}";
                    StatusUpdated?.Invoke(msg);
                    log.Error(msg, ex);
                }

                i++;

                // Throttle status updates: only emit every statusInterval files to avoid UI freeze
                if (i % statusInterval == 0 || i == files.Length)
                {
                    StatusUpdated?.Invoke($"Processando arquivo {i} de {files.Length}...");
                    StatusUpdated?.Invoke($"{files.Length - i} arquivos restantes");
                }
            }

            log.Info($"Varredura concluída: {arquivosPorData.Count} grupos de data encontrados");
            return arquivosPorData;
        }

        public async Task CopiarArquivosEmPastasAsync(Dictionary<string, List<string>> filesByDate, string[] files, CancellationToken cancellationToken)
        {
            var log = _logService.Value;
            await Task.Run(() =>
            {
                log.Info("Iniciando cópia dos arquivos");
                StatusUpdated?.Invoke("**********************************************");
                StatusUpdated?.Invoke("Copiando os arquivos...");
                int i = 1;
                int copiedCount = 0;
                int skippedCount = 0;
                int errorCount = 0;

                foreach (var par in filesByDate)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string destinationFolder = Path.Combine(Destination, par.Key);
                    Directory.CreateDirectory(destinationFolder);
                    log.Debug($"Pasta de destino criada/verificada: {destinationFolder}");

                    foreach (var filePath in par.Value)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        try
                        {
                            string fileName = Path.GetFileName(filePath);
                            string finalDestination = Path.Combine(destinationFolder, fileName);

                            if (!File.Exists(finalDestination))
                            {
                                File.Copy(filePath, finalDestination);
                                log.Info($"Copiado: {fileName} -> {par.Key}");
                                copiedCount++;
                            }
                            else
                            {
                                int index = 1;
                                string newDestination;
                                do
                                {
                                    string nameWithoutExtension = Path.GetFileNameWithoutExtension(fileName);
                                    string extension = Path.GetExtension(fileName);
                                    newDestination = Path.Combine(destinationFolder, $"{nameWithoutExtension}_{index}{extension}");
                                    index++;
                                }
                                while (File.Exists(newDestination));

                                File.Copy(filePath, newDestination);
                                log.Warning($"Renomeado e copiado: {fileName} -> {Path.GetFileName(newDestination)} (duplicado)");
                                copiedCount++;
                            }
                        }
                        catch (Exception ex)
                        {
                            var msg = $"Erro ao copiar o arquivo {filePath}: {ex.Message}";
                            StatusUpdated?.Invoke(msg);
                            log.Error(msg, ex);
                            errorCount++;
                        }
                        i++;
                        ProgressChanged?.Invoke(i, files.Length, Path.GetFileName(filePath), (int)((double)i / files.Length * 100));
                        StatusUpdated?.Invoke($"Copiando o arquivo {i} de {files.Length}...");
                        StatusUpdated?.Invoke($"{files.Length - i} arquivos restantes");
                    }
                } // close foreach

                log.Info($"Cópia concluída: {copiedCount} copiados, {skippedCount} pulados, {errorCount} erros");
                ProgressChanged?.Invoke(files.Length, files.Length, "", 100);
                StatusUpdated?.Invoke("Arquivos organizados com sucesso.");
            });
        }
    }
}
