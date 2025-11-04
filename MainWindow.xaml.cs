using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DancingProgressBars
{
    public partial class MainWindow : Window
    {
        private const int ProgressBarCount = 3;
        private readonly List<ProgressBarInfo> _progressBarInfos = new();

        public MainWindow()
        {
            InitializeComponent();
            CreateProgressBars();
        }

        private void CreateProgressBars()
        {
            var random = new Random();
            var colors = new[] { Colors.Red, Colors.Yellow, Colors.Green };
            
            for (int i = 0; i < ProgressBarCount; i++)
            {
                var progressBar = new ProgressBar
                {
                    Height = 30,
                    Margin = new Thickness(0, 10, 0, 10),
                    Minimum = 0,
                    Maximum = 100,
                    Value = 0,
                    Foreground = new SolidColorBrush(colors[i])
                };

                var label = new Label
                {
                    Content = $"Thread {i + 1}",
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(0, 5, 0, 0)
                };

                var startButton = new Button
                {
                    Content = "Start",
                    Width = 80,
                    Height = 30,
                    Margin = new Thickness(0, 5, 5, 5)
                };

                var pauseButton = new Button
                {
                    Content = "Pause",
                    Width = 80,
                    Height = 30,
                    Margin = new Thickness(0, 5, 5, 5),
                    IsEnabled = false
                };

                var resumeButton = new Button
                {
                    Content = "Resume",
                    Width = 80,
                    Height = 30,
                    Margin = new Thickness(0, 5, 5, 5),
                    IsEnabled = false
                };

                var stopButton = new Button
                {
                    Content = "Stop",
                    Width = 80,
                    Height = 30,
                    Margin = new Thickness(0, 5, 0, 5),
                    IsEnabled = false
                };

                var buttonPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Margin = new Thickness(0, 5, 0, 0)
                };

                buttonPanel.Children.Add(startButton);
                buttonPanel.Children.Add(pauseButton);
                buttonPanel.Children.Add(resumeButton);
                buttonPanel.Children.Add(stopButton);

                var stackPanel = new StackPanel();
                stackPanel.Children.Add(label);
                stackPanel.Children.Add(progressBar);
                stackPanel.Children.Add(buttonPanel);

                ProgressBarsPanel.Children.Add(stackPanel);

                var info = new ProgressBarInfo
                {
                    ProgressBar = progressBar,
                    Random = new Random(random.Next()),
                    UpdateInterval = random.Next(50, 200),
                    CancellationTokenSource = null,
                    PauseEvent = new ManualResetEventSlim(true),
                    StartButton = startButton,
                    PauseButton = pauseButton,
                    ResumeButton = resumeButton,
                    StopButton = stopButton
                };

                startButton.Click += (s, e) => StartThread(info);
                pauseButton.Click += (s, e) => PauseThread(info);
                resumeButton.Click += (s, e) => ResumeThread(info);
                stopButton.Click += (s, e) => StopThread(info);

                _progressBarInfos.Add(info);
            }
        }

        private void StartThread(ProgressBarInfo info)
        {
            if (info.CancellationTokenSource != null)
                return;

            info.CancellationTokenSource = new CancellationTokenSource();
            info.PauseEvent.Set();

            info.StartButton.IsEnabled = false;
            info.PauseButton.IsEnabled = true;
            info.StopButton.IsEnabled = true;

            info.ProgressBar.Value = 0;
            
            _ = UpdateProgressBarAsync(info, info.CancellationTokenSource.Token)
                .ContinueWith(task =>
                {
                    if (task.IsFaulted)
                    {
                        Dispatcher.Invoke(() =>
                        {
                            StopThread(info);
                        });
                    }
                }, TaskContinuationOptions.OnlyOnFaulted);
        }

        private void PauseThread(ProgressBarInfo info)
        {
            if (info.CancellationTokenSource == null || info.CancellationTokenSource.IsCancellationRequested)
                return;

            info.PauseEvent.Reset();
            info.PauseButton.IsEnabled = false;
            info.ResumeButton.IsEnabled = true;
        }

        private void ResumeThread(ProgressBarInfo info)
        {
            if (info.CancellationTokenSource == null || info.CancellationTokenSource.IsCancellationRequested)
                return;

            info.PauseEvent.Set();
            info.ResumeButton.IsEnabled = false;
            info.PauseButton.IsEnabled = true;
        }

        private void StopThread(ProgressBarInfo info)
        {
            info.CancellationTokenSource?.Cancel();
            info.PauseEvent.Set();

            info.StartButton.IsEnabled = true;
            info.PauseButton.IsEnabled = false;
            info.ResumeButton.IsEnabled = false;
            info.StopButton.IsEnabled = false;

            info.ProgressBar.Value = 0;
            info.CancellationTokenSource?.Dispose();
            info.CancellationTokenSource = null;
        }

        private async Task UpdateProgressBarAsync(ProgressBarInfo info, CancellationToken cancellationToken)
        {
            await Task.Run(async () =>
            {
                try
                {
                    double currentValue = info.Random.Next(0, 101);
                    
                    await Dispatcher.InvokeAsync(() =>
                    {
                        info.ProgressBar.Value = currentValue;
                    }, System.Windows.Threading.DispatcherPriority.Background);
                    
                    while (!cancellationToken.IsCancellationRequested)
                    {
                        info.PauseEvent.Wait(cancellationToken);

                        if (cancellationToken.IsCancellationRequested)
                            break;

                        currentValue = await Dispatcher.InvokeAsync(() =>
                        {
                            return info.ProgressBar.Value;
                        }, System.Windows.Threading.DispatcherPriority.Background);

                        // Случайное изменение значения: то вправо (увеличение), то влево (уменьшение)
                        var change = info.Random.Next(-5, 6); // от -5 до +5
                        var newValue = Math.Max(0, Math.Min(100, currentValue + change));

                        await Dispatcher.InvokeAsync(() =>
                        {
                            info.ProgressBar.Value = newValue;
                        }, System.Windows.Threading.DispatcherPriority.Background);

                        await Task.Delay(info.UpdateInterval, cancellationToken);
                    }
                }
                catch (OperationCanceledException)
                {
                    // Ожидаемое исключение при отмене
                }
                catch (Exception ex)
                {
                    
                    System.Diagnostics.Debug.WriteLine($"Ошибка в потоке: {ex.Message}");
                }
            }, cancellationToken);
        }

        protected override void OnClosed(EventArgs e)
        {
            foreach (var info in _progressBarInfos)
            {
                info.CancellationTokenSource?.Cancel();
                info.CancellationTokenSource?.Dispose();
                info.PauseEvent.Dispose();
            }
            base.OnClosed(e);
        }
    }

    public class ProgressBarInfo
    {
        public ProgressBar ProgressBar { get; set; } = null!;
        public Random Random { get; set; } = null!;
        public int UpdateInterval { get; set; }
        public CancellationTokenSource? CancellationTokenSource { get; set; }
        public ManualResetEventSlim PauseEvent { get; set; } = null!;
        public Button StartButton { get; set; } = null!;
        public Button PauseButton { get; set; } = null!;
        public Button ResumeButton { get; set; } = null!;
        public Button StopButton { get; set; } = null!;
    }
}

