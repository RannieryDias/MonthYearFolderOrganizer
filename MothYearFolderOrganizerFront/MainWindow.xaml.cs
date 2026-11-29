using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Threading;
using MothYearFolderOrganizerFront;

namespace MothYearFolderOrganizerFront
{
    public partial class MainWindow : Window
    {
        private readonly Organizer _organizer = new Organizer();
        private readonly List<string> _recentFolders = new();
        private readonly List<string> _statusLines = new();
        private CancellationTokenSource _cts;
        private bool _isBusy;
        private bool _canCancel;

        private string _origin;
        private double _progressValue;
        private string _progressText;
        private string _statusLog;
        private int _statusCount;
        private int _progressCurrent;
        private int _progressTotal;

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
                BtnOrganize.IsEnabled = !_isBusy;
                BtnSelectFolder.IsEnabled = !_isBusy;
                BtnCancel.Visibility = _isBusy ? Visibility.Visible : Visibility.Collapsed;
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
                ProgressBar.Value = value;
            }
        }

        public string ProgressText
        {
            get => _progressText;
            set
            {
                _progressText = value;
                OnPropertyChanged(nameof(ProgressText));
                ProgressTextControl.Text = value;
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

        public System.Collections.ObjectModel.ObservableCollection<string> RecentFolders { get; } = new();

        public MainWindow()
        {
            InitializeComponent();

            BtnSelectFolder.Click += Button_Click_1;
            BtnOrganize.Click += Button_Click;
            BtnCancel.Click += Button_Click_Cancel;

            _organizer.StatusUpdated += OnStatusUpdated;
            _organizer.ProgressChanged += OnProgressChanged;

            LoadRecentFolders();
        }

        private async void Button_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy)
                return;

            if (string.IsNullOrWhiteSpace(Origin))
            {
                StatusLog = "Selecione uma pasta de origem primeiro.";
                return;
            }

            IsBusy = true;
            _canCancel = true;
            BtnCancel.Visibility = Visibility.Visible;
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
                BtnCancel.Visibility = Visibility.Collapsed;
            }
        }

        private void Button_Click_1(object sender, RoutedEventArgs e)
        {
            using (var dialog = new FolderBrowserDialog())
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
            // TODO: Load recent folders from settings
        }

        private void AddRecentFolder(string folderPath)
        {
            if (!RecentFolders.Contains(folderPath))
            {
                RecentFolders.Insert(0, folderPath);
                if (RecentFolders.Count > 10)
                    RecentFolders.RemoveAt(RecentFolders.Count - 1);
            }
        }

        private void Button_Click_Cancel(object sender, RoutedEventArgs e)
        {
            _cts?.Cancel();
        }

        private void OnStatusUpdated(string mensagem)
        {
            _statusCount++;
            _statusLines.Add(mensagem);

            Dispatcher.Invoke(() =>
            {
                StatusLog = string.Join(Environment.NewLine, _statusLines);
                // Atualiza o contadores de resumo simplesmente para UI
            });
        }

        private void OnProgressChanged(int currentFile, int totalFiles, string currentFileName, int percentage)
        {
            _progressCurrent = currentFile;
            _progressTotal = totalFiles;
            _progressValue = percentage;
            _progressText = totalFiles > 0
                ? $"{currentFile} de {totalFiles} arquivos - {currentFileName}"
                : $"{currentFile} arquivos - {currentFileName}";

            Dispatcher.Invoke(() =>
            {
                ProgressBar.Value = percentage;
                ProgressTextControl.Text = _progressText;
            });
        }

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
