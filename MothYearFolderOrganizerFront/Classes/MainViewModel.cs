using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace MothYearFolderOrganizerFront
{
    public class MainViewModel : INotifyPropertyChanged
    {
        private readonly Organizer _organizer = new Organizer();
        private readonly List<string> _statusLines = new();
        private CancellationTokenSource _cts;
        private bool _isBusy;
        private bool _canCancel;

        private string _origin;
        private double _progressValue;
        private string _progressText;
        private string _statusLog;
        private int _statusCount;

        public event PropertyChangedEventHandler PropertyChanged;

        public string Origin
        {
            get => _origin;
            set
            {
                _origin = value;
                OnPropertyChanged(nameof(Origin));
            }
        }

        public bool IsBusy
        {
            get => _isBusy;
            set
            {
                _isBusy = value;
                OnPropertyChanged(nameof(IsBusy));
                OnPropertyChanged(nameof(CanCancel));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool CanCancel => _canCancel && _isBusy;

        public double ProgressValue
        {
            get => _progressValue;
            set
            {
                _progressValue = value;
                OnPropertyChanged(nameof(ProgressValue));
            }
        }

        public string ProgressText
        {
            get => _progressText;
            set
            {
                _progressText = value;
                OnPropertyChanged(nameof(ProgressText));
            }
        }

        public string StatusLog
        {
            get => _statusLog;
            set
            {
                _statusLog = value;
                OnPropertyChanged(nameof(StatusLog));
            }
        }

        public ObservableCollection<string> RecentFolders { get; set; } = new();

        public ICommand SelectFolderCommand { get; }
        public ICommand OrganizeCommand { get; }
        public ICommand CancelCommand { get; }

        public MainViewModel()
        {
            SelectFolderCommand = new RelayCommand(SelectFolder, _ => !IsBusy);
            OrganizeCommand = new RelayCommand(async _ => await OrganizeAsync(), _ => !IsBusy && !string.IsNullOrWhiteSpace(Origin));
            CancelCommand = new RelayCommand(Cancel, _ => CanCancel);

            _organizer.StatusUpdated += OnStatusUpdated;
            _organizer.ProgressChanged += OnProgressChanged;

            LoadRecentFolders();
        }

        private async Task OrganizeAsync()
        {
            if (IsBusy)
                return;

            if (string.IsNullOrWhiteSpace(Origin))
            {
                StatusLog = "Selecione uma pasta de origem primeiro.";
                return;
            }

            IsBusy = true;
            _canCancel = true;
            _cts = new CancellationTokenSource();
            _statusLines.Clear();
            StatusLog = string.Empty;
            ProgressValue = 0;
            ProgressText = "Iniciando...";

            _organizer.Origin = Origin;
            _organizer.Destination = Path.Combine(Origin, "Imagens Organizadas");

            try
            {
                await _organizer.OrganizeAsync(_cts.Token);
            }
            catch (OperationCanceledException)
            {
                OnStatusUpdated("Operação cancelada pelo usuário.");
            }
            catch (Exception ex)
            {
                OnStatusUpdated($"Erro: {ex.Message}");
            }
            finally
            {
                IsBusy = false;
                _canCancel = false;
            }
        }

        private void SelectFolder(object parameter)
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = "Selecione uma pasta";
                dialog.ShowNewFolderButton = true;

                var result = dialog.ShowDialog();

                if (result == System.Windows.Forms.DialogResult.OK)
                {
                    Origin = dialog.SelectedPath;
                    AddRecentFolder(Origin);
                }
            }
        }

        private void LoadRecentFolders()
        {
            try
            {
                var settingsPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "MonthYearFolderOrganizer",
                    "recent_folders.json"
                );

                if (File.Exists(settingsPath))
                {
                    var json = File.ReadAllText(settingsPath);
                    var serializer = new DataContractJsonSerializer(typeof(List<string>));
                    using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                    {
                        var loaded = serializer.ReadObject(stream) as List<string>;
                        if (loaded != null)
                        {
                            foreach (var folder in loaded)
                            {
                                if (!RecentFolders.Contains(folder))
                                    RecentFolders.Add(folder);
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
                // Ignore file read errors
            }
        }

        private void AddRecentFolder(string folderPath)
        {
            if (!RecentFolders.Contains(folderPath))
            {
                RecentFolders.Insert(0, folderPath);
                if (RecentFolders.Count > 10)
                    RecentFolders.RemoveAt(RecentFolders.Count - 1);
                SaveRecentFolders();
            }
        }

        private void SaveRecentFolders()
        {
            try
            {
                var settingsPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "MonthYearFolderOrganizer",
                    "recent_folders.json"
                );

                var folder = Path.GetDirectoryName(settingsPath);
                if (!Directory.Exists(folder))
                    Directory.CreateDirectory(folder);

                var serializer = new DataContractJsonSerializer(typeof(List<string>));
                using (var stream = new MemoryStream())
                {
                    serializer.WriteObject(stream, RecentFolders.ToList());
                    File.WriteAllText(settingsPath, Encoding.UTF8.GetString(stream.ToArray()));
                }
            }
            catch (Exception)
            {
                // Ignore file write errors
            }
        }

        private void Cancel(object parameter)
        {
            _cts?.Cancel();
        }

        private void OnStatusUpdated(string mensagem)
        {
            _statusCount++;
            _statusLines.Add(mensagem);

            Application.Current?.Dispatcher.Invoke(() =>
            {
                StatusLog = string.Join(Environment.NewLine, _statusLines);
            });
        }

        private void OnProgressChanged(int currentFile, int totalFiles, string currentFileName, int percentage)
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                ProgressValue = percentage;
                ProgressText = totalFiles > 0
                    ? $"{currentFile} de {totalFiles} arquivos - {currentFileName}"
                    : $"{currentFile} arquivos - {currentFileName}";
            });
        }

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class RelayCommand : ICommand
    {
        private readonly Action<object> _execute;
        private readonly Func<object, bool> _canExecute;

        public RelayCommand(Action<object> execute, Func<object, bool> canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public event EventHandler CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }

        public bool CanExecute(object parameter) => _canExecute?.Invoke(parameter) ?? true;

        public void Execute(object parameter) => _execute(parameter);
    }
}