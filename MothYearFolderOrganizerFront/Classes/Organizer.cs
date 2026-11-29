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
        public event Action<string> StatusUpdated;
        public event Action<int, int, string, int> ProgressChanged;
        private string _exePath = Assembly.GetExecutingAssembly().Location;
        public string Origin, Destination;

        public void Organize()
        {
            throw new NotImplementedException("Use OrganizeAsync instead. Multithreading implementation will be added in Phase 2.");
        }

        public async Task OrganizeAsync(CancellationToken cancellationToken = default)
        {
            if (Origin == null)
            {
                Origin = Path.GetDirectoryName(_exePath);  // Caminho da pasta com as imagens
            }

            Destination = $@"{Origin}\Imagens Organizadas"; // Caminho onde serão salvas as pastas organizadas

            if (!Directory.Exists(Origin))
            {
                StatusUpdated.Invoke("A pasta de origem não existe.");
                return;
            }

            var files = Directory.GetFiles(Origin, "*.*", SearchOption.AllDirectories);
            StatusUpdated.Invoke($"Foram encontrados {files.Length} na pasta");
            ProgressChanged?.Invoke(0, files.Length, "", 0);
            var filesDict = SearchFiles(files);
            await CopiarArquivosEmPastasAsync(filesDict, files, cancellationToken);
        }

        public Dictionary<string, List<string>> SearchFiles(string[] files)
        {
            var arquivosPorData = new Dictionary<string, List<string>>();

            StatusUpdated?.Invoke("**********************************************");
            StatusUpdated?.Invoke("Varrendo os arquivos...");

            int i = 1;

            foreach (var arquivo in files)
            {
                var fileName = Path.GetFileName(arquivo);
                ProgressChanged?.Invoke(i, files.Length, fileName, (int)((double)i / files.Length * 100));
                StatusUpdated?.Invoke($"Abrindo o arquivo {i} de {files.Length}...");
                StatusUpdated?.Invoke($"{files.Length - i} arquivos restantes");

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
                    }

                    arquivosPorData[chaveAnoMes].Add(arquivo);
                }
                catch (Exception ex)
                {
                    StatusUpdated?.Invoke($"Erro ao acessar arquivo {arquivo}: {ex.Message}");
                }

                i++;
            }

            return arquivosPorData;
        }

        public async Task CopiarArquivosEmPastasAsync(Dictionary<string, List<string>> filesByDate, string[] files, CancellationToken cancellationToken)
        {
            await Task.Run(() =>
            {
                StatusUpdated.Invoke("**********************************************");
                StatusUpdated.Invoke("Copiando os arquivos...");
                int i = 1;
                foreach (var par in filesByDate)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    string destinationFolder = Path.Combine(Destination, par.Key);
                    Directory.CreateDirectory(destinationFolder);

                    foreach (var filePath in par.Value)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        try
                        {
                            StatusUpdated.Invoke($"Copiando o arquivo {i} de {files.Length}...");
                            StatusUpdated.Invoke($"{files.Length - i} arquivos restantes");
                            ProgressChanged?.Invoke(i, files.Length, Path.GetFileName(filePath), (int)((double)i / files.Length * 100));
                            string fileName = Path.GetFileName(filePath);
                            string finalDestination = Path.Combine(destinationFolder, fileName);

                            if (!File.Exists(finalDestination))
                            {
                                File.Copy(filePath, finalDestination);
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
                            }
                        }
                        catch (Exception ex)
                        {
                            StatusUpdated.Invoke($"Erro ao copiar o arquivo {filePath}: {ex.Message}");
                        }
                        i++;
                    }
                } // close foreach

                ProgressChanged?.Invoke(files.Length, files.Length, "", 100);
                StatusUpdated.Invoke("Arquivos organizados com sucesso.");
            });
        }
    }
}
