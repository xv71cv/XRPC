using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using XRPC.Models;
using XRPC.Services;

namespace XRPC.UI
{
    public class MainWindow : Window
    {
        private readonly RpcConfig _config;
        private readonly DiscordIpcClient _ipc;
        private readonly DispatcherTimer _uiTimer;
        private readonly DateTime _sessionStartUtc = DateTime.UtcNow;

        private System.Windows.Forms.NotifyIcon _trayIcon;
        private bool _forceExit = false;

        // Form inputs
        private TextBox _txtClientId;
        private ComboBox _cmbType;
        private TextBox _txtDetails;
        private TextBox _txtDetailsUrl;
        private TextBox _txtState;
        private TextBox _txtStateUrl;
        private TextBox _txtLargeImg;
        private TextBox _txtLargeText;
        private TextBox _txtLargeUrl;
        private TextBox _txtSmallImg;
        private TextBox _txtSmallText;
        private CheckBox _chkTimer;
        private TextBox _txtOffsetHours;
        private TextBox _txtBtn1Label;
        private TextBox _txtBtn1Url;
        private TextBox _txtBtn2Label;
        private TextBox _txtBtn2Url;
        private CheckBox _chkTray;
        private CheckBox _chkStartup;

        private Button _btnConnect;
        private Button _btnDisconnect;
        private Button _btnUploadLarge;
        private Button _btnUploadSmall;

        // Right column preview & status
        private Ellipse _statusDot;
        private TextBlock _lblConnStatus;
        private TextBlock _lblPreviewType;
        private TextBlock _lblPreviewDetails;
        private TextBlock _lblPreviewState;
        private TextBlock _lblPreviewTimer;
        private Image _imgPreviewLarge;
        private Border _badgeSmallBorder;
        private Image _imgPreviewSmall;
        private TextBlock _lblPlaceholderIcon;
        private Button _previewBtn1;
        private Button _previewBtn2;
        private TextBox _txtLogs;

        private string _lastLargeUrl = "";
        private string _lastSmallUrl = "";

        private static SolidColorBrush B(string hex)
        {
            SolidColorBrush brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        public MainWindow(RpcConfig config, bool isSmokeTest)
        {
            _config = config ?? new RpcConfig();
            _ipc = new DiscordIpcClient();

            Title = "XRPC — Özel Discord Rich Presence";
            Width = 940;
            Height = 680;
            MinWidth = 860;
            MinHeight = 600;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = B("#18181B");
            Foreground = B("#F4F4F5");
            FontFamily = new FontFamily("Segoe UI");

            BitmapImage logo = LoadEmbeddedLogo();
            if (logo != null) Icon = logo;

            BuildUi(logo);
            LoadConfigIntoForm();
            SetupLogListener();

            if (!isSmokeTest)
            {
                SetupTrayIcon();
            }

            _uiTimer = new DispatcherTimer();
            _uiTimer.Interval = TimeSpan.FromSeconds(1);
            _uiTimer.Tick += delegate { UpdateTimerPreview(); };
            _uiTimer.Start();

            UpdatePreview();

            if (!isSmokeTest && !string.IsNullOrWhiteSpace(_config.ClientId))
            {
                Dispatcher.BeginInvoke(new Action(delegate { ConnectOrUpdateAsync(); }), DispatcherPriority.Background);
            }
        }

        private void BuildUi(BitmapImage logo)
        {
            Grid root = new Grid { Margin = new Thickness(16) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Top Header
            Grid header = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel brandPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (logo != null)
            {
                brandPanel.Children.Add(new Image { Source = logo, Width = 30, Height = 30, Margin = new Thickness(0, 0, 10, 0) });
            }
            StackPanel titleStack = new StackPanel();
            titleStack.Children.Add(new TextBlock { Text = "XRPC — Discord Rich Presence", FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = B("#F4F4F5") });
            titleStack.Children.Add(new TextBlock { Text = "Kendi resmini (PC / URL / GIF), durum yazını ve butonlarını ayarla  •  github.com/xv71cv/XRPC", FontSize = 11.5, Foreground = B("#A1A1AA") });
            brandPanel.Children.Add(titleStack);
            Grid.SetColumn(brandPanel, 0);
            header.Children.Add(brandPanel);

            StackPanel topBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _btnConnect = MakeButton("Bağlan / Güncelle", "#5865F2", "#FFFFFF", true);
            _btnConnect.Margin = new Thickness(0, 0, 8, 0);
            _btnConnect.Click += delegate { ConnectOrUpdateAsync(); };

            _btnDisconnect = MakeButton("Durdur", "#27272A", "#E4E4E7", false);
            _btnDisconnect.Click += delegate { DisconnectPresence(); };

            topBtns.Children.Add(_btnConnect);
            topBtns.Children.Add(_btnDisconnect);
            Grid.SetColumn(topBtns, 1);
            header.Children.Add(topBtns);

            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // Main Two-Column Content
            Grid body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });

            // LEFT COLUMN: Scrollable Form
            ScrollViewer scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(0, 0, 6, 0)
            };
            StackPanel form = new StackPanel();

            // Section 1: Discord Connection
            StackPanel secConn = CreateSection("Discord Bağlantısı");
            secConn.Children.Add(MakeLabel("Application ID (Client ID)"));
            Grid clientRow = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            clientRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            clientRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _txtClientId = MakeTextBox("Ör: 1234567890123456789");
            Grid.SetColumn(_txtClientId, 0);
            Button btnPortal = MakeButton("Developer Portal", "#27272A", "#93C5FD", false);
            btnPortal.Margin = new Thickness(8, 0, 0, 0);
            btnPortal.Click += delegate
            {
                try { Process.Start(new ProcessStartInfo("https://discord.com/developers/applications") { UseShellExecute = true }); } catch { }
            };
            Grid.SetColumn(btnPortal, 1);
            clientRow.Children.Add(_txtClientId);
            clientRow.Children.Add(btnPortal);
            secConn.Children.Add(clientRow);
            secConn.Children.Add(new TextBlock
            {
                Text = "İpucu: Discord Developer Portal -> New Application -> General Information -> Application ID kopyala.",
                FontSize = 11,
                Foreground = B("#71717A"),
                TextWrapping = TextWrapping.Wrap
            });
            form.Children.Add(WrapSection(secConn));

            // Section 2: Status Texts
            StackPanel secStatus = CreateSection("Durum Bilgileri");
            secStatus.Children.Add(MakeLabel("Aktivite Türü"));
            _cmbType = new ComboBox
            {
                Background = B("#121215"),
                Foreground = B("#F4F4F5"),
                BorderBrush = B("#32323A"),
                Padding = new Thickness(8, 6, 8, 6),
                Margin = new Thickness(0, 0, 0, 8),
                FontSize = 12.5
            };
            _cmbType.Items.Add(new ComboBoxItem { Content = "Oynuyor (Playing)", Tag = "PLAYING" });
            _cmbType.Items.Add(new ComboBoxItem { Content = "Dinliyor (Listening)", Tag = "LISTENING" });
            _cmbType.Items.Add(new ComboBoxItem { Content = "İzliyor (Watching)", Tag = "WATCHING" });
            _cmbType.Items.Add(new ComboBoxItem { Content = "Yarışıyor (Competing)", Tag = "COMPETING" });
            _cmbType.SelectionChanged += delegate { UpdatePreview(); };
            secStatus.Children.Add(_cmbType);

            _txtDetails = AddLabeledInput(secStatus, "Ana Satır (Details)", "Ör: Özel durum başlığı");
            _txtDetailsUrl = AddLabeledInput(secStatus, "Ana Satır Tıklama URL (Opsiyonel)", "https://...");
            _txtState = AddLabeledInput(secStatus, "Alt Satır (State)", "Ör: Alt açıklama yazısı");
            _txtStateUrl = AddLabeledInput(secStatus, "Alt Satır Tıklama URL (Opsiyonel)", "https://...");
            form.Children.Add(WrapSection(secStatus));

            // Section 3: Images (Custom URL / GIF / Local PC Upload)
            StackPanel secImgs = CreateSection("Görseller (İstediğin Resmi Koy!)");
            secImgs.Children.Add(MakeLabel("Büyük Görsel (URL / GIF veya PC'den Yükle)"));
            Grid largeRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            largeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            largeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _txtLargeImg = MakeTextBox("https://... veya PC'den Resim Seç");
            Grid.SetColumn(_txtLargeImg, 0);
            _btnUploadLarge = MakeButton("PC'den Resim Seç & Yükle", "#16A34A", "#FFFFFF", true);
            _btnUploadLarge.Margin = new Thickness(8, 0, 0, 0);
            _btnUploadLarge.Click += async delegate { await PickAndUploadImageAsync(_txtLargeImg, _btnUploadLarge, "PC'den Resim Seç & Yükle"); };
            Grid.SetColumn(_btnUploadLarge, 1);
            largeRow.Children.Add(_txtLargeImg);
            largeRow.Children.Add(_btnUploadLarge);
            secImgs.Children.Add(largeRow);

            _txtLargeText = AddLabeledInput(secImgs, "Büyük Görsel Hover Yazısı", "Fareyle üzerine gelince görünen yazı");
            _txtLargeUrl = AddLabeledInput(secImgs, "Büyük Görsel Tıklama URL (Opsiyonel)", "https://...");

            secImgs.Children.Add(MakeLabel("Küçük Rozet Görseli (Opsiyonel)"));
            Grid smallRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            smallRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            smallRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _txtSmallImg = MakeTextBox("https://... veya Asset Key");
            Grid.SetColumn(_txtSmallImg, 0);
            _btnUploadSmall = MakeButton("PC'den Seç", "#27272A", "#E4E4E7", false);
            _btnUploadSmall.Margin = new Thickness(8, 0, 0, 0);
            _btnUploadSmall.Click += async delegate { await PickAndUploadImageAsync(_txtSmallImg, _btnUploadSmall, "PC'den Seç"); };
            Grid.SetColumn(_btnUploadSmall, 1);
            smallRow.Children.Add(_txtSmallImg);
            smallRow.Children.Add(_btnUploadSmall);
            secImgs.Children.Add(smallRow);

            _txtSmallText = AddLabeledInput(secImgs, "Küçük Rozet Hover Yazısı", "Ör: Doğrulandı");
            form.Children.Add(WrapSection(secImgs));

            // Section 4: Timer & Buttons
            StackPanel secTimer = CreateSection("Sayaç (Timer) & Butonlar (Max 2)");
            _chkTimer = new CheckBox
            {
                Content = "Geçen süreyi göster (00:00 elapsed)",
                Foreground = B("#E4E4E7"),
                Margin = new Thickness(0, 2, 0, 8)
            };
            _chkTimer.Checked += delegate { UpdatePreview(); };
            _chkTimer.Unchecked += delegate { UpdatePreview(); };
            secTimer.Children.Add(_chkTimer);

            _txtOffsetHours = AddLabeledInput(secTimer, "Saat Ofseti (0 = normal sayaç, ör: 24 = 24 saat önce başlamış gibi)", "0");
            _txtBtn1Label = AddLabeledInput(secTimer, "Buton 1 Yazısı (Opsiyonel)", "Ör: GitHub / Sunucu");
            _txtBtn1Url = AddLabeledInput(secTimer, "Buton 1 URL", "https://...");
            _txtBtn2Label = AddLabeledInput(secTimer, "Buton 2 Yazısı (Opsiyonel)", "Ör: Web Sitesi");
            _txtBtn2Url = AddLabeledInput(secTimer, "Buton 2 URL", "https://...");
            form.Children.Add(WrapSection(secTimer));

            // Section 5: App Preferences
            StackPanel secPrefs = CreateSection("Uygulama Ayarları");
            _chkTray = new CheckBox
            {
                Content = "Pencereyi kapatınca sistem tepsisine (Tray) küçült",
                Foreground = B("#E4E4E7"),
                Margin = new Thickness(0, 2, 0, 6)
            };
            _chkStartup = new CheckBox
            {
                Content = "Windows açılışında otomatik başlat",
                Foreground = B("#E4E4E7"),
                Margin = new Thickness(0, 0, 0, 10)
            };
            _chkStartup.Checked += delegate { ToggleStartup(true); };
            _chkStartup.Unchecked += delegate { ToggleStartup(false); };
            secPrefs.Children.Add(_chkTray);
            secPrefs.Children.Add(_chkStartup);

            Button btnSaveOnly = MakeButton("Ayarları Kaydet", "#27272A", "#E4E4E7", false);
            btnSaveOnly.HorizontalAlignment = HorizontalAlignment.Left;
            btnSaveOnly.Click += delegate
            {
                SyncFormToConfig();
                _config.Save();
                Logger.Success("Ayarlar config.json dosyasına kaydedildi.");
            };
            secPrefs.Children.Add(btnSaveOnly);
            form.Children.Add(WrapSection(secPrefs));

            scroll.Content = form;
            Grid.SetColumn(scroll, 0);
            body.Children.Add(scroll);

            // RIGHT COLUMN: Live Discord Card Preview + Status + Logs
            Grid rightCol = new Grid();
            rightCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rightCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rightCol.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Status Bar Card
            Border statusCard = new Border
            {
                Background = B("#1F1F23"),
                BorderBrush = B("#2E2E35"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(0, 0, 0, 12)
            };
            StackPanel statusRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _statusDot = new Ellipse { Width = 10, Height = 10, Fill = B("#71717A"), Margin = new Thickness(0, 0, 10, 0) };
            _lblConnStatus = new TextBlock { Text = "Bağlı değil — Client ID girip Bağlan'a bas", FontSize = 12.5, Foreground = B("#D4D4D8") };
            statusRow.Children.Add(_statusDot);
            statusRow.Children.Add(_lblConnStatus);
            statusCard.Child = statusRow;
            Grid.SetRow(statusCard, 0);
            rightCol.Children.Add(statusCard);

            // Discord Activity Live Preview Card
            Border previewWrap = new Border
            {
                Background = B("#111214"),
                BorderBrush = B("#2E2E35"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(16),
                Margin = new Thickness(0, 0, 0, 12)
            };
            StackPanel previewStack = new StackPanel();
            previewStack.Children.Add(new TextBlock
            {
                Text = "CANLI DİSCORD ÖNİZLEMESİ",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = B("#949BA4"),
                Margin = new Thickness(0, 0, 0, 10)
            });

            _lblPreviewType = new TextBlock
            {
                Text = "OYNUYOR",
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = B("#DBDEE1"),
                Margin = new Thickness(0, 0, 0, 8)
            };
            previewStack.Children.Add(_lblPreviewType);

            Grid actGrid = new Grid();
            actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Image container (84x84) + Small Badge overlay
            Grid imgBox = new Grid { Width = 84, Height = 84, Margin = new Thickness(0, 0, 14, 0) };
            Border largeFrame = new Border
            {
                Width = 84,
                Height = 84,
                CornerRadius = new CornerRadius(10),
                Background = B("#1E1F22"),
                ClipToBounds = true
            };
            Grid largeInner = new Grid();
            _lblPlaceholderIcon = new TextBlock
            {
                Text = "IMG",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = B("#52525B"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _imgPreviewLarge = new Image { Stretch = Stretch.UniformToFill };
            largeInner.Children.Add(_lblPlaceholderIcon);
            largeInner.Children.Add(_imgPreviewLarge);
            largeFrame.Child = largeInner;
            imgBox.Children.Add(largeFrame);

            _badgeSmallBorder = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(14),
                Background = B("#111214"),
                BorderBrush = B("#111214"),
                BorderThickness = new Thickness(2),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, -4, -4),
                Visibility = Visibility.Collapsed,
                ClipToBounds = true
            };
            _imgPreviewSmall = new Image { Stretch = Stretch.UniformToFill };
            _badgeSmallBorder.Child = _imgPreviewSmall;
            imgBox.Children.Add(_badgeSmallBorder);

            Grid.SetColumn(imgBox, 0);
            actGrid.Children.Add(imgBox);

            // Text info right of image
            StackPanel actText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _lblPreviewDetails = new TextBlock
            {
                Text = "XRPC ile Özel Durum",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = B("#F2F3F5"),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _lblPreviewState = new TextBlock
            {
                Text = "Kendi resmini ve yazılarını ayarla",
                FontSize = 12.5,
                Foreground = B("#DBDEE1"),
                Margin = new Thickness(0, 2, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _lblPreviewTimer = new TextBlock
            {
                Text = "00:00:00 elapsed",
                FontSize = 12,
                Foreground = B("#23A55A"),
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 4, 0, 0)
            };
            actText.Children.Add(_lblPreviewDetails);
            actText.Children.Add(_lblPreviewState);
            actText.Children.Add(_lblPreviewTimer);
            Grid.SetColumn(actText, 1);
            actGrid.Children.Add(actText);
            previewStack.Children.Add(actGrid);

            _previewBtn1 = MakePreviewButton("Buton 1");
            _previewBtn2 = MakePreviewButton("Buton 2");
            previewStack.Children.Add(_previewBtn1);
            previewStack.Children.Add(_previewBtn2);

            previewWrap.Child = previewStack;
            Grid.SetRow(previewWrap, 1);
            rightCol.Children.Add(previewWrap);

            // Live Logs Card
            Border logCard = new Border
            {
                Background = B("#1F1F23"),
                BorderBrush = B("#2E2E35"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12)
            };
            Grid logGrid = new Grid();
            logGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            logGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            TextBlock logHead = new TextBlock { Text = "CANLI LOGLAR", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = B("#A1A1AA"), Margin = new Thickness(0, 0, 0, 6) };
            Grid.SetRow(logHead, 0);
            logGrid.Children.Add(logHead);

            _txtLogs = new TextBox
            {
                IsReadOnly = true,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = B("#121215"),
                Foreground = B("#A1A1AA"),
                BorderThickness = new Thickness(0),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.5,
                Padding = new Thickness(8)
            };
            Grid.SetRow(_txtLogs, 1);
            logGrid.Children.Add(_txtLogs);
            logCard.Child = logGrid;

            Grid.SetRow(logCard, 2);
            rightCol.Children.Add(logCard);

            Grid.SetColumn(rightCol, 2);
            body.Children.Add(rightCol);

            Grid.SetRow(body, 1);
            root.Children.Add(body);
            Content = root;
        }

        private StackPanel CreateSection(string title)
        {
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = B("#F4F4F5"),
                Margin = new Thickness(0, 0, 0, 8)
            });
            return sp;
        }

        private Border WrapSection(StackPanel content)
        {
            return new Border
            {
                Background = B("#1F1F23"),
                BorderBrush = B("#2E2E35"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14),
                Margin = new Thickness(0, 0, 0, 12),
                Child = content
            };
        }

        private TextBlock MakeLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 11.5,
                Foreground = B("#A1A1AA"),
                Margin = new Thickness(0, 0, 0, 4)
            };
        }

        private TextBox MakeTextBox(string tooltip)
        {
            TextBox tb = new TextBox
            {
                Background = B("#121215"),
                Foreground = B("#F4F4F5"),
                CaretBrush = B("#F4F4F5"),
                BorderBrush = B("#32323A"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 6, 8, 6),
                FontSize = 12.5,
                ToolTip = tooltip
            };
            tb.TextChanged += delegate { UpdatePreview(); };
            return tb;
        }

        private TextBox AddLabeledInput(StackPanel parent, string label, string tooltip)
        {
            parent.Children.Add(MakeLabel(label));
            TextBox tb = MakeTextBox(tooltip);
            tb.Margin = new Thickness(0, 0, 0, 8);
            parent.Children.Add(tb);
            return tb;
        }

        private Button MakeButton(string text, string bgHex, string fgHex, bool bold)
        {
            return new Button
            {
                Content = text,
                Background = B(bgHex),
                Foreground = B(fgHex),
                BorderBrush = B("#3F3F46"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 7, 14, 7),
                FontSize = 12.5,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                Cursor = Cursors.Hand
            };
        }

        private Button MakePreviewButton(string text)
        {
            return new Button
            {
                Content = text,
                Background = B("#4E5058"),
                Foreground = B("#FFFFFF"),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 8, 0, 0),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Visibility = Visibility.Collapsed
            };
        }

        private void LoadConfigIntoForm()
        {
            _txtClientId.Text = _config.ClientId;
            for (int i = 0; i < _cmbType.Items.Count; i++)
            {
                ComboBoxItem item = _cmbType.Items[i] as ComboBoxItem;
                if (item != null && Convert.ToString(item.Tag) == _config.ActivityType)
                {
                    _cmbType.SelectedIndex = i;
                    break;
                }
            }
            if (_cmbType.SelectedIndex < 0) _cmbType.SelectedIndex = 0;

            _txtDetails.Text = _config.Details;
            _txtDetailsUrl.Text = _config.DetailsUrl;
            _txtState.Text = _config.State;
            _txtStateUrl.Text = _config.StateUrl;
            _txtLargeImg.Text = _config.LargeImage;
            _txtLargeText.Text = _config.LargeText;
            _txtLargeUrl.Text = _config.LargeUrl;
            _txtSmallImg.Text = _config.SmallImage;
            _txtSmallText.Text = _config.SmallText;
            _chkTimer.IsChecked = _config.ShowTimer;
            _txtOffsetHours.Text = _config.TimerOffsetHours.ToString(System.Globalization.CultureInfo.InvariantCulture);
            _txtBtn1Label.Text = _config.Button1Label;
            _txtBtn1Url.Text = _config.Button1Url;
            _txtBtn2Label.Text = _config.Button2Label;
            _txtBtn2Url.Text = _config.Button2Url;
            _chkTray.IsChecked = _config.MinimizeToTray;
            _chkStartup.IsChecked = StartupManager.IsEnabled();
        }

        private void SyncFormToConfig()
        {
            _config.ClientId = (_txtClientId.Text ?? "").Trim();
            ComboBoxItem sel = _cmbType.SelectedItem as ComboBoxItem;
            _config.ActivityType = sel != null ? Convert.ToString(sel.Tag) : "PLAYING";
            _config.Details = _txtDetails.Text ?? "";
            _config.DetailsUrl = _txtDetailsUrl.Text ?? "";
            _config.State = _txtState.Text ?? "";
            _config.StateUrl = _txtStateUrl.Text ?? "";
            _config.LargeImage = _txtLargeImg.Text ?? "";
            _config.LargeText = _txtLargeText.Text ?? "";
            _config.LargeUrl = _txtLargeUrl.Text ?? "";
            _config.SmallImage = _txtSmallImg.Text ?? "";
            _config.SmallText = _txtSmallText.Text ?? "";
            _config.ShowTimer = _chkTimer.IsChecked == true;

            double offset = 0;
            double.TryParse((_txtOffsetHours.Text ?? "0").Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out offset);
            _config.TimerOffsetHours = offset;

            _config.Button1Label = _txtBtn1Label.Text ?? "";
            _config.Button1Url = _txtBtn1Url.Text ?? "";
            _config.Button2Label = _txtBtn2Label.Text ?? "";
            _config.Button2Url = _txtBtn2Url.Text ?? "";
            _config.MinimizeToTray = _chkTray.IsChecked == true;
            _config.Normalize();
        }

        private async Task PickAndUploadImageAsync(TextBox targetBox, Button triggerBtn, string defaultText)
        {
            using (System.Windows.Forms.OpenFileDialog dlg = new System.Windows.Forms.OpenFileDialog())
            {
                dlg.Title = "Discord Rich Presence İçin Resim Seç";
                dlg.Filter = "Resim Dosyaları (*.png;*.jpg;*.jpeg;*.gif;*.webp)|*.png;*.jpg;*.jpeg;*.gif;*.webp";
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

                triggerBtn.IsEnabled = false;
                triggerBtn.Content = "Yükleniyor...";
                Logger.Info("Resim yükleniyor: " + System.IO.Path.GetFileName(dlg.FileName));

                try
                {
                    string url = await ImageUploader.UploadToCatboxAsync(dlg.FileName);
                    targetBox.Text = url;
                    Logger.Success("Resim yüklendi ve eklendi: " + url);
                }
                catch (Exception ex)
                {
                    Logger.Error("Resim yükleme hatası: " + ex.Message);
                    MessageBox.Show("Resim yüklenemedi:\n" + ex.Message, "XRPC Resim Yükleme", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                finally
                {
                    triggerBtn.Content = defaultText;
                    triggerBtn.IsEnabled = true;
                }
            }
        }

        private async void ConnectOrUpdateAsync()
        {
            SyncFormToConfig();
            _config.Save();

            if (string.IsNullOrWhiteSpace(_config.ClientId))
            {
                Logger.Warn("Lütfen önce Discord Application ID (Client ID) girin.");
                _lblConnStatus.Text = "Client ID gerekli!";
                _statusDot.Fill = B("#F59E0B");
                return;
            }

            _btnConnect.IsEnabled = false;
            _lblConnStatus.Text = "Discord'a bağlanılıyor...";
            _statusDot.Fill = B("#F59E0B");

            RpcConfig snapshot = RpcConfig.Load();
            string err = "";
            bool ok = await Task.Run(delegate
            {
                return _ipc.UpdatePresence(snapshot, out err);
            });

            _btnConnect.IsEnabled = true;
            if (ok)
            {
                string userText = string.IsNullOrEmpty(_ipc.ConnectedUsername) ? "Aktif" : "@" + _ipc.ConnectedUsername;
                _lblConnStatus.Text = string.Format("Bağlı ({0} • Pipe #{1})", userText, _ipc.PipeIndex);
                _statusDot.Fill = B("#22C55E");
            }
            else
            {
                _lblConnStatus.Text = "Hata: " + err;
                _statusDot.Fill = B("#EF4444");
                Logger.Error(err);
            }
        }

        private void DisconnectPresence()
        {
            _ipc.Disconnect();
            _statusDot.Fill = B("#71717A");
            _lblConnStatus.Text = "Durduruldu (Bağlı değil)";
        }

        private void ToggleStartup(bool enable)
        {
            try
            {
                StartupManager.SetEnabled(enable);
                Logger.Info(enable ? "Windows açılışında başlatma açıldı." : "Windows açılışında başlatma kapatıldı.");
            }
            catch (Exception ex)
            {
                Logger.Error("Başlangıç ayarı değiştirilemedi: " + ex.Message);
            }
        }

        private void UpdatePreview()
        {
            if (_lblPreviewDetails == null) return;

            ComboBoxItem sel = _cmbType.SelectedItem as ComboBoxItem;
            string tag = sel != null ? Convert.ToString(sel.Tag) : "PLAYING";
            if (tag == "LISTENING") _lblPreviewType.Text = "DİNLİYOR";
            else if (tag == "WATCHING") _lblPreviewType.Text = "İZLİYOR";
            else if (tag == "COMPETING") _lblPreviewType.Text = "YARIŞIYOR";
            else _lblPreviewType.Text = "OYNUYOR";

            _lblPreviewDetails.Text = string.IsNullOrWhiteSpace(_txtDetails.Text) ? "Ana satır boş" : _txtDetails.Text;
            _lblPreviewState.Text = string.IsNullOrWhiteSpace(_txtState.Text) ? "" : _txtState.Text;
            _lblPreviewState.Visibility = string.IsNullOrWhiteSpace(_txtState.Text) ? Visibility.Collapsed : Visibility.Visible;

            UpdateTimerPreview();

            if (!string.IsNullOrWhiteSpace(_txtBtn1Label.Text) && RpcConfig.IsValidHttpUrl(_txtBtn1Url.Text))
            {
                _previewBtn1.Content = _txtBtn1Label.Text.Trim();
                _previewBtn1.Visibility = Visibility.Visible;
            }
            else
            {
                _previewBtn1.Visibility = Visibility.Collapsed;
            }

            if (!string.IsNullOrWhiteSpace(_txtBtn2Label.Text) && RpcConfig.IsValidHttpUrl(_txtBtn2Url.Text))
            {
                _previewBtn2.Content = _txtBtn2Label.Text.Trim();
                _previewBtn2.Visibility = Visibility.Visible;
            }
            else
            {
                _previewBtn2.Visibility = Visibility.Collapsed;
            }

            string largeVal = (_txtLargeImg.Text ?? "").Trim();
            if (largeVal != _lastLargeUrl)
            {
                _lastLargeUrl = largeVal;
                LoadPreviewImageAsync(largeVal, _imgPreviewLarge, _lblPlaceholderIcon);
            }

            string smallVal = (_txtSmallImg.Text ?? "").Trim();
            if (smallVal != _lastSmallUrl)
            {
                _lastSmallUrl = smallVal;
                LoadSmallBadgeAsync(smallVal);
            }
        }

        private void UpdateTimerPreview()
        {
            if (_lblPreviewTimer == null) return;
            if (_chkTimer.IsChecked != true)
            {
                _lblPreviewTimer.Visibility = Visibility.Collapsed;
                return;
            }
            _lblPreviewTimer.Visibility = Visibility.Visible;

            double offsetHours = 0;
            double.TryParse((_txtOffsetHours.Text ?? "0").Replace(',', '.'), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out offsetHours);
            if (offsetHours < 0) offsetHours = 0;
            if (offsetHours > 99999) offsetHours = 99999;

            TimeSpan elapsed = (DateTime.UtcNow - _sessionStartUtc) + TimeSpan.FromHours(offsetHours);
            int totalHours = (int)elapsed.TotalHours;
            _lblPreviewTimer.Text = string.Format("{0:D2}:{1:D2}:{2:D2} elapsed", totalHours, elapsed.Minutes, elapsed.Seconds);
        }

        private async void LoadPreviewImageAsync(string src, Image targetImg, TextBlock placeholder)
        {
            if (string.IsNullOrWhiteSpace(src) ||
                (!src.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                 !src.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
            {
                targetImg.Source = null;
                placeholder.Text = string.IsNullOrWhiteSpace(src) ? "IMG" : "KEY";
                placeholder.Visibility = Visibility.Visible;
                return;
            }

            try
            {
                using (HttpClient client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(10);
                    byte[] data = await client.GetByteArrayAsync(src);
                    BitmapImage bmp = BytesToBitmap(data);
                    if (_lastLargeUrl == src && bmp != null)
                    {
                        targetImg.Source = bmp;
                        placeholder.Visibility = Visibility.Collapsed;
                    }
                }
            }
            catch
            {
                if (_lastLargeUrl == src)
                {
                    targetImg.Source = null;
                    placeholder.Text = "URL";
                    placeholder.Visibility = Visibility.Visible;
                }
            }
        }

        private async void LoadSmallBadgeAsync(string src)
        {
            if (string.IsNullOrWhiteSpace(src) ||
                (!src.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                 !src.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
            {
                _imgPreviewSmall.Source = null;
                _badgeSmallBorder.Visibility = Visibility.Collapsed;
                return;
            }

            try
            {
                using (HttpClient client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(10);
                    byte[] data = await client.GetByteArrayAsync(src);
                    BitmapImage bmp = BytesToBitmap(data);
                    if (_lastSmallUrl == src && bmp != null)
                    {
                        _imgPreviewSmall.Source = bmp;
                        _badgeSmallBorder.Visibility = Visibility.Visible;
                    }
                }
            }
            catch
            {
                if (_lastSmallUrl == src)
                {
                    _imgPreviewSmall.Source = null;
                    _badgeSmallBorder.Visibility = Visibility.Collapsed;
                }
            }
        }

        private static BitmapImage BytesToBitmap(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return null;
            using (MemoryStream ms = new MemoryStream(bytes))
            {
                BitmapImage bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = ms;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
        }

        private void SetupLogListener()
        {
            string[] existing = Logger.GetRecentLines();
            for (int i = 0; i < existing.Length; i++)
            {
                _txtLogs.AppendText(existing[i] + Environment.NewLine);
            }
            _txtLogs.ScrollToEnd();

            Logger.LogAdded += delegate(string line)
            {
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    _txtLogs.AppendText(line + Environment.NewLine);
                    _txtLogs.ScrollToEnd();
                }));
            };
        }

        private void SetupTrayIcon()
        {
            try
            {
                _trayIcon = new System.Windows.Forms.NotifyIcon();
                _trayIcon.Text = "XRPC — Discord Rich Presence";
                _trayIcon.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
                _trayIcon.Visible = true;
                _trayIcon.DoubleClick += delegate { RestoreFromTray(); };

                System.Windows.Forms.ContextMenu menu = new System.Windows.Forms.ContextMenu();
                menu.MenuItems.Add("Aç", delegate { RestoreFromTray(); });
                menu.MenuItems.Add("Durumu Güncelle", delegate { Dispatcher.BeginInvoke(new Action(delegate { ConnectOrUpdateAsync(); })); });
                menu.MenuItems.Add("-");
                menu.MenuItems.Add("Çıkış", delegate
                {
                    _forceExit = true;
                    Close();
                });
                _trayIcon.ContextMenu = menu;
            }
            catch { }
        }

        private void RestoreFromTray()
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!_forceExit && _chkTray != null && _chkTray.IsChecked == true && _trayIcon != null)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            if (_uiTimer != null) _uiTimer.Stop();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            _ipc.Dispose();
            base.OnClosed(e);
        }

        private static BitmapImage LoadEmbeddedLogo()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream("XRPC.Logo.png"))
                {
                    if (s == null) return null;
                    BitmapImage bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = s;
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
            }
            catch
            {
                return null;
            }
        }
    }
}
