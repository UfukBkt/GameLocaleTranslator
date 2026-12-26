using System.Text;
using System.Text.Json;
using GameLocaleTranslator.Memory;
using GameLocaleTranslator.Models;
using GameLocaleTranslator.Placeholders;
using GameLocaleTranslator.Po;
using GameLocaleTranslator.Translators;
using GameLocaleTranslator.MultiFormat;
using GameLocale.MultiFormat;
using GameLocale.ProviderAdapters;

namespace GameLocaleTranslator;

public sealed class MainForm : Form
{
    private readonly ComboBox _sourceLanguage = new() { DropDownStyle=ComboBoxStyle.DropDownList, Width=130 };
    private readonly ComboBox _targetLanguage = new() { DropDownStyle=ComboBoxStyle.DropDownList, Width=130 };
    private readonly NumericUpDown _localPort = new() { Minimum=1,Maximum=65535,Value=1234,Width=80 };
    private readonly ComboBox _formatComboBox = new() { DropDownStyle=ComboBoxStyle.DropDownList, Width=205 };
    private readonly TextBox _csvSource = new() { Width=110, PlaceholderText="Kaynak sütun" };
    private readonly TextBox _csvTarget = new() { Width=110, PlaceholderText="Hedef sütun" };
    private readonly ComboBox _csvSeparator = new() { DropDownStyle=ComboBoxStyle.DropDownList, Width=75 };
    private readonly TextBox _sourceTextBox = new() { Dock = DockStyle.Fill };
    private readonly Button _browseButton = new() { Text = "Gözat...", Width = 90, Dock = DockStyle.Right };

    private readonly TextBox _outputTextBox = new() { Dock = DockStyle.Fill };
    private readonly Button _saveButton = new() { Text = "Kaydet...", Width = 90, Dock = DockStyle.Right };

    private readonly TextBox _memoryTextBox = new() { Dock = DockStyle.Fill };
    private readonly Button _resetMemoryButton = new() { Text = "Belleği Sıfırla", Width = 130, Dock = DockStyle.Right };

    private readonly ComboBox _modelComboBox = new()
    {
        DropDownStyle = ComboBoxStyle.DropDown,
        Text = "gemma4:12b-it-q4_K_M",
        Dock = DockStyle.Fill,
        AutoCompleteMode = AutoCompleteMode.SuggestAppend,
        AutoCompleteSource = AutoCompleteSource.ListItems
    };

    private readonly Button _refreshModelsButton = new()
    {
        Text = "Yenile",
        Width = 90,
        Dock = DockStyle.Right
    };

    private readonly NumericUpDown _batchSize = new() { Minimum = 1, Maximum = 50, Value = 5, Width = 140 };
    private readonly NumericUpDown _maximumEntries = new() { Minimum = 0, Maximum = int.MaxValue, Value = 0, Width = 140 };
    private readonly CheckBox _skipFilled = new() { Text = "Mevcut dolu MsgStr satırlarını atla", Checked = true, AutoSize = true };

    private readonly Button _startButton = new() { Text = "Başlat", Width = 110 };
    private readonly Button _cancelButton = new() { Text = "İptal", Width = 110, Enabled = false };
    private readonly Button _restoreButton = new() { Text = "Yedekten Geri Yükle", Width = 150 };
    private readonly ProgressBar _progressBar = new() { Dock = DockStyle.Fill, Minimum = 0, Maximum = 100 };
    private readonly Label _statusLabel = new() { Text = "Hazır", Dock = DockStyle.Fill, AutoSize = false };
    private readonly TextBox _logTextBox = new()
    {
        Dock = DockStyle.Fill,
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        WordWrap = true
    };

    private readonly ComboBox _providerComboBox = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        Dock = DockStyle.Fill
    };

    private readonly TextBox[] _geminiApiKeyTextBoxes = Enumerable.Range(1, 1)
        .Select(index => new TextBox
        {
            Name = $"ApiKey{index}",
            Dock = DockStyle.Fill,
            UseSystemPasswordChar = true,
            Visible = true,
            Enabled = true
        })
        .ToArray();

    private readonly ComboBox _geminiModelComboBox = new()
    {
        DropDownStyle = ComboBoxStyle.DropDown,
        Text = "gemini-2.5-flash",
        Dock = DockStyle.Fill,
        AutoCompleteMode = AutoCompleteMode.SuggestAppend,
        AutoCompleteSource = AutoCompleteSource.ListItems
    };

    private readonly Button _showGeminiApiKeyButton = new()
    {
        Text = "Göster",
        Width = 70,
        Dock = DockStyle.Right
    };

    private CancellationTokenSource? _cancellation;

    private readonly Panel _ollamaPanel;
    private readonly Panel _geminiPanel;

    public MainForm()
    {
        Text = "Game Locale Translator";
        MinimumSize = new Size(760, 680);
        Size = new Size(1000, 820);
        StartPosition = FormStartPosition.CenterScreen;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            Padding = new Padding(10),
            RowCount = 10, AutoScroll = true
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        root.Controls.Add(new Label { Text = "Kaynak dosya:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 1);
        root.Controls.Add(MakeBrowseRow(_sourceTextBox, _browseButton), 1, 1);

        root.Controls.Add(new Label { Text = "Çıktı dosyası:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 2);
        root.Controls.Add(MakeBrowseRow(_outputTextBox, _saveButton), 1, 2);

        root.Controls.Add(new Label { Text = "Çeviri Belleği:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 3);
        root.Controls.Add(MakeBrowseRow(_memoryTextBox, _resetMemoryButton), 1, 3);

        root.Controls.Add(new Label { Text = "Çeviri Sağlayıcısı:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 4);
        root.Controls.Add(_providerComboBox, 1, 4);

        _ollamaPanel = MakeProviderRow("Ollama Model:", MakeBrowseRow(_modelComboBox, _refreshModelsButton));
        _geminiPanel = MakeGeminiProviderPanel();

        root.Controls.Add(_ollamaPanel, 1, 5);
        root.Controls.Add(_geminiPanel, 1, 5);
        root.Controls.Add(new Label { Text = "Sağlayıcı Ayarı:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 5);

        var options = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, AutoSize = false, Height = 76 };
        options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        options.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        options.Controls.Add(MakeOptionRow("Batch boyutu", _batchSize), 0, 0);
        options.Controls.Add(MakeOptionRow("Maksimum kayıt (0=Tamamı)", _maximumEntries), 1, 0);
        options.Controls.Add(_skipFilled, 2, 0);
        root.Controls.Add(new Label { Text = "Ufak Seçenekler:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 6);
        root.Controls.Add(options, 1, 6);

        var actionRow = new FlowLayoutPanel { Dock = DockStyle.Fill, Height = 45, Padding = new Padding(0, 5, 0, 5) };
        actionRow.Controls.Add(_startButton);
        actionRow.Controls.Add(_cancelButton);
        actionRow.Controls.Add(_restoreButton);
        root.Controls.Add(new Label { Text = "İşlem:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 7);
        root.Controls.Add(actionRow, 1, 7);

        root.Controls.Add(new Label { Text = "İlerleme:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 8);
        var progressPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Height = 55 };
        progressPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        progressPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        progressPanel.Controls.Add(_progressBar, 0, 0);
        progressPanel.Controls.Add(_statusLabel, 0, 1);
        root.Controls.Add(progressPanel, 1, 8);

        root.Controls.Add(new Label { Text = "Log:", Dock = DockStyle.Fill, TextAlign = ContentAlignment.TopLeft }, 0, 9);
        root.Controls.Add(_logTextBox, 1, 9);
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 82));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 170));

        _formatComboBox.Items.AddRange(new object[]{"Godot / GNU PO", "Minecraft Java JSON", "Stardew SMAPI JSON", "Minecraft Bedrock .lang", "Unity CSV"});
        _formatComboBox.SelectedIndex=0;
        _csvSeparator.Items.AddRange(new object[]{"Virgül", "Noktalı virgül", "TAB"});_csvSeparator.SelectedIndex=0;
        var formatRow = new FlowLayoutPanel { Dock=DockStyle.Fill, AutoScroll=true, WrapContents=true };
        _sourceLanguage.Items.AddRange(Enum.GetValues<Language>().Cast<object>().ToArray());_targetLanguage.Items.AddRange(Enum.GetValues<Language>().Cast<object>().ToArray());
        _sourceLanguage.SelectedItem=Language.English;_targetLanguage.SelectedItem=Language.Turkish;
        formatRow.Controls.AddRange(new Control[]{_formatComboBox,new Label{Text="Kaynak dil",AutoSize=true},_sourceLanguage,new Label{Text="Hedef dil",AutoSize=true},_targetLanguage,new Label{Text="Yerel port (LM/llama)",AutoSize=true},_localPort,_csvSource,_csvTarget,_csvSeparator});
        root.Controls.Add(new Label{Text="Dosya biçimi:",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,0);
        root.Controls.Add(formatRow,1,0);
        Controls.Add(root);

        var initialDirectory = Environment.CurrentDirectory;

        _sourceTextBox.Text = string.Empty;
        _outputTextBox.Text = string.Empty;
        _memoryTextBox.Text = Path.Combine(AppContext.BaseDirectory, "translation_memory.json");

        _modelComboBox.Items.AddRange(new object[] { "gemma4:12b-it-q4_K_M", "llama3.1:8b" });
        _modelComboBox.Text = "gemma4:12b-it-q4_K_M";

        _geminiModelComboBox.Items.AddRange(new object[]
        {
            "gemini-2.5-flash",
            "gemini-2.5-pro",
            "gemini-2.5-flash-lite"
        });
        _geminiModelComboBox.Text = "gemini-2.5-flash";


        _providerComboBox.Items.AddRange(new object[] { "Ollama", "LM Studio", "llama.cpp" });
        _providerComboBox.SelectedItem = "Ollama";

        _browseButton.Click += (_, _) => BrowseSource(initialDirectory);
        _saveButton.Click += (_, _) => BrowseOutput(initialDirectory);
        _resetMemoryButton.Click += (_, _) => ResetMemory();
        _showGeminiApiKeyButton.Click += (_, _) =>
        {
            foreach (var apiKeyTextBox in _geminiApiKeyTextBoxes)
                apiKeyTextBox.UseSystemPasswordChar = !apiKeyTextBox.UseSystemPasswordChar;

            _showGeminiApiKeyButton.Text = _geminiApiKeyTextBoxes[0].UseSystemPasswordChar ? "Göster" : "Gizle";
        };
        _startButton.Click += async (_, _) => await StartTranslationAsync();
        _cancelButton.Click += (_, _) =>
        {
            _cancellation?.Cancel();
            _cancelButton.Enabled = false;
            Log("İşlem iptal isteği gönderildi.", "Uyarı");
        };
        _refreshModelsButton.Click += async (_, _) => await RefreshModelsAsync();
        Load += async (_, _) => await RefreshModelsAsync();
        _providerComboBox.SelectedIndexChanged += (_, _) =>
        {
            _batchSize.Value=5;
            _modelComboBox.Items.Clear();
            if(_providerComboBox.SelectedItem?.ToString()=="Ollama"){_modelComboBox.Items.Add("gemma4:12b-it-q4_K_M");_modelComboBox.Text="gemma4:12b-it-q4_K_M";}
            else{_localPort.Value=_providerComboBox.SelectedItem?.ToString()=="LM Studio"?1234:8080;_modelComboBox.Text=string.Empty;}
            UpdateFormatControls();
            UpdateProviderControls();
        };
        _restoreButton.Click += (_, _) => RestoreLatestBackup();
        _formatComboBox.SelectedIndexChanged += (_,_) => { _sourceTextBox.Clear();_outputTextBox.Clear();UpdateFormatControls(); };
        _sourceLanguage.SelectedIndexChanged += (_,_) => { _outputTextBox.Clear();UpdateFormatControls(); };
        _targetLanguage.SelectedIndexChanged += (_,_) => { _outputTextBox.Clear();UpdateFormatControls(); };
        UpdateFormatControls();
        UpdateProviderControls();
        UpdateFormatControls();

        Log("Arayüz hazır.", "Bilgi");
    }

    private static Panel MakeBrowseRow(Control control, Button button)
    {
        var panel = new Panel { Dock = DockStyle.Fill, Height = 34 };
        control.Dock = DockStyle.Fill;
        panel.Controls.Add(control);
        panel.Controls.Add(button);
        return panel;
    }

    private static Panel MakeOptionRow(string labelText, NumericUpDown numeric)
    {
        var panel = new Panel { Dock = DockStyle.Fill, Height = 72 };
        panel.Controls.Add(new Label
        {
            Text = labelText,
            Dock = DockStyle.Top,
            Height = 28,
            TextAlign = ContentAlignment.MiddleLeft
        });
        numeric.Visible = true;
        numeric.Enabled = true;
        numeric.Dock = DockStyle.None;
        numeric.Location = new Point(0, 30);
        numeric.Size = new Size(140, 28);
        panel.Controls.Add(numeric);
        return panel;
    }

    private void BrowseSource(string initialDirectory)
    {
        using var dialog = new OpenFileDialog
        {
            Filter = FormatFilter(),
            InitialDirectory = Directory.Exists(Path.GetDirectoryName(_sourceTextBox.Text))
                ? Path.GetDirectoryName(_sourceTextBox.Text)!
                : initialDirectory
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            _sourceTextBox.Text = dialog.FileName;
            if (string.IsNullOrWhiteSpace(_outputTextBox.Text))
            {
                var sourceName = Path.GetFileNameWithoutExtension(dialog.FileName);
                _outputTextBox.Text = Path.Combine(Path.GetDirectoryName(dialog.FileName)!, $"{sourceName}_{Languages.Code(TargetLanguage())}{SelectedExtension()}");
            }
        }
    }

    private void BrowseOutput(string initialDirectory)
    {
        using var dialog = new SaveFileDialog
        {
            Filter = FormatFilter(),
            InitialDirectory = Directory.Exists(Path.GetDirectoryName(_outputTextBox.Text))
                ? Path.GetDirectoryName(_outputTextBox.Text)!
                : initialDirectory
        };

        if (dialog.ShowDialog(this) == DialogResult.OK)
            _outputTextBox.Text = dialog.FileName;
    }

    private void ResetMemory()
    {
        var result = MessageBox.Show(this,
            "Çeviri belleği dosyasını sıfırlamak istediğinize emin misiniz?",
            "Belleği Sıfırla",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);

        if (result != DialogResult.Yes)
            return;

        try
        {
            if (File.Exists(_memoryTextBox.Text))
                File.Delete(_memoryTextBox.Text);

            Log("Çeviri belleği sıfırlandı.", "Başarı");
        }
        catch (Exception ex)
        {
            Log($"Bellek sıfırlanamadı: {ex.Message}", "Hata");
            MessageBox.Show(this, ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task StartTranslationAsync()
    {
        try
        {
            await RunTranslationAsync();
        }
        catch (OperationCanceledException) when (_cancellation?.IsCancellationRequested == true)
        {
            _statusLabel.Text = "İşlem iptal edildi.";
            Log("İşlem iptal edildi.", "Uyarı");
        }
        catch (Exception ex)
        {
            _statusLabel.Text = "İşlem başlatılamadı.";
            Log($"Hata: {ex.Message}", "Hata");
            MessageBox.Show(this, ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            SetRunning(false);
            _cancellation?.Dispose();
            _cancellation = null;
            UpdateFormatControls();
        }
    }

    private Language SourceLanguage()=>_sourceLanguage.SelectedItem is Language l?l:throw new InvalidOperationException("Kaynak dil seçin.");
    private Language TargetLanguage()=>_targetLanguage.SelectedItem is Language l?l:throw new InvalidOperationException("Hedef dil seçin.");
    private string SelectedModel()=>!string.IsNullOrWhiteSpace(_modelComboBox.Text)?_modelComboBox.Text.Trim():_providerComboBox.SelectedItem?.ToString()=="Ollama"?"gemma4:12b-it-q4_K_M":throw new InvalidOperationException("Yerel sunucuyu başlatın, portu seçin ve model listesini yenileyin.");
    private Provider SelectedCompatible()=>_providerComboBox.SelectedItem?.ToString() switch{"LM Studio"=>Provider.LMStudio,"llama.cpp"=>Provider.LlamaCpp,_=>throw new InvalidOperationException("Yerel sağlayıcı seçin.")};
    private ITextTranslator CreateLocalTranslator(string model)=>_providerComboBox.SelectedItem?.ToString()=="Ollama" ? new OllamaTranslator(model,source:SourceLanguage(),target:TargetLanguage()) : new OpenAiCompatibleTranslator(SelectedCompatible(),(int)_localPort.Value,model,SourceLanguage(),TargetLanguage());
    private string MemoryKey(TranslationEntry entry) => TranslationProtocol.CacheKey(_providerComboBox.SelectedItem?.ToString()=="Ollama"?"Ollama:11434":$"{_providerComboBox.SelectedItem}:{_localPort.Value}",SelectedModel(),SourceLanguage(),TargetLanguage(),entry.Context,entry.MsgId,entry.PluralIndex,entry.SingularMsgId);

    private string SelectedExtension()=>_formatComboBox.SelectedIndex switch {0=>".po",1 or 2=>".json",3=>".lang",4=>".csv",_=>throw new InvalidOperationException("Dosya biçimi seçin.")};
    private string FormatFilter()=> $"Seçilen biçim (*{SelectedExtension()})|*{SelectedExtension()}";
    private void UpdateFormatControls()
    {
        bool po=_formatComboBox.SelectedIndex==0, csv=_formatComboBox.SelectedIndex==4;
        _csvSource.Visible=csv;_csvTarget.Visible=csv;_csvSeparator.Visible=csv;
        bool idle=_cancellation is null;
        _memoryTextBox.Enabled=po&&idle;_resetMemoryButton.Enabled=po&&idle;_skipFilled.Enabled=po&&idle;_restoreButton.Enabled=po&&idle;
        _providerComboBox.Enabled=idle;_localPort.Enabled=idle&&_providerComboBox.SelectedItem?.ToString()!="Ollama";
    }
    private async Task RunMultiFormatAsync()
    {
        if(_providerComboBox.SelectedItem?.ToString() is not ("Ollama" or "LM Studio" or "llama.cpp"))throw new InvalidOperationException("Yalnız doğrulanan yerel sağlayıcıları seçin.");
        Format format=_formatComboBox.SelectedIndex switch{1=>Format.MinecraftJavaJson,2=>Format.SmapiJson,3=>Format.BedrockLang,4=>Format.UnityCsv,_=>throw new InvalidOperationException("Desteklenmeyen biçim.")};
        CsvMapping? mapping=format==Format.UnityCsv?new(_csvSource.Text.Trim(),_csvTarget.Text.Trim(),_csvSeparator.SelectedIndex switch{0=>',',1=>';',2=>'\t',_=>throw new InvalidOperationException("Ayırıcı seçin.")}):null;
        if(string.IsNullOrWhiteSpace(_sourceTextBox.Text)||string.IsNullOrWhiteSpace(_outputTextBox.Text))throw new InvalidOperationException("Kaynak ve yeni çıktı yolunu seçin.");
        string model=SelectedModel();
        _cancellation=new CancellationTokenSource();SetRunning(true);_progressBar.Value=0;
        var report=await MultiFormatTranslationPipeline.TranslateNewAsync(_sourceTextBox.Text.Trim(),_outputTextBox.Text.Trim(),format,mapping,CreateLocalTranslator(model),(int)_batchSize.Value,(int)_maximumEntries.Value,_cancellation.Token,(done,total)=>{_progressBar.Value=total==0?100:done*100/total;_statusLabel.Text=$"İşleniyor: {done}/{total}";});
        _progressBar.Value=100;_statusLabel.Text=$"Toplam {report.Total}, çevrilen {report.Translated}, korunan {report.Skipped}";
        Log(_statusLabel.Text,"Başarı");
    }
    private async Task RunTranslationAsync()
    {
        Languages.ValidatePair(SourceLanguage(),TargetLanguage());
        if(_formatComboBox.SelectedIndex!=0){await RunMultiFormatAsync();return;}
        if(!Languages.SupportsPoTarget(TargetLanguage()))throw new InvalidOperationException("PO biçiminde Rusça hedef desteklenmiyor; üç çoğul biçimi gerekir.");
        var sourcePath = _sourceTextBox.Text.Trim();
        var outputPath = _outputTextBox.Text.Trim();
        var memoryPath = _memoryTextBox.Text.Trim();

        if (!File.Exists(sourcePath))
        {
            Log("Kaynak .po dosyası bulunamadı.", "Hata");
            MessageBox.Show(this, "Kaynak .po dosyası bulunamadı.", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (string.IsNullOrWhiteSpace(outputPath))
        {
            Log("Geçerli ve kaynak dosyadan farklı bir çıktı yolu seçilmelidir.", "Hata");
            return;
        }

        if (string.IsNullOrWhiteSpace(memoryPath))
        {
            Log("Çeviri belleği yolu boş olamaz.", "Hata");
            return;
        }

        sourcePath = Path.GetFullPath(sourcePath);
        outputPath = Path.GetFullPath(outputPath);
        memoryPath = Path.GetFullPath(memoryPath);
        if (string.Equals(sourcePath, outputPath, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(memoryPath, outputPath, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(memoryPath, sourcePath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Kaynak, çıktı ve çeviri belleği için ayrı dosyalar seçin.");

        var batchSize = (int)_batchSize.Value;
        var maximumEntries = (int)_maximumEntries.Value;

        _cancellation = new CancellationTokenSource();
        var cancellationToken = _cancellation.Token;

        SetRunning(true);
        _progressBar.Value = 0;

        var poHandler = new PoFileHandler();
        var memory = new TranslationMemoryStore(memoryPath);

        // Kaynak yapısını koruyarak mevcut Türkçe çıktıyı birleştir.
        var poEntries = poHandler.Read(sourcePath);
        if(!string.Equals(poHandler.DetectedLanguage,Languages.Code(TargetLanguage()),StringComparison.OrdinalIgnoreCase)||!string.Equals(poHandler.DetectedSourceLanguage,Languages.Code(SourceLanguage()),StringComparison.OrdinalIgnoreCase))foreach(var e in poEntries)e.MsgStr=string.Empty;
        var existingHandler=new PoFileHandler();var existingEntries=File.Exists(outputPath)?existingHandler.Read(outputPath):[];
        if(File.Exists(outputPath)&&(!string.Equals(existingHandler.DetectedLanguage,Languages.Code(TargetLanguage()),StringComparison.OrdinalIgnoreCase)||!string.Equals(existingHandler.DetectedSourceLanguage,Languages.Code(SourceLanguage()),StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("Mevcut PO kaynak/hedef dil çifti doğrulanamadı veya farklı; yeni çıktı seçin.");
        var entries = TranslationEntryMerger.MergeIntoSource(poEntries, existingEntries);

        ITextTranslator translator;
        if (string.Equals(_providerComboBox.SelectedItem?.ToString(), "Gemini", StringComparison.OrdinalIgnoreCase))
        {
            if(SourceLanguage()!=Language.English||TargetLanguage()!=Language.Turkish)throw new InvalidOperationException("Gemini bu sürümde yalnız İngilizce-Türkçe için desteklenir.");
            var apiKeys = _geminiApiKeyTextBoxes
                .Select(textBox => textBox.Text.Trim())
                .Where(key => !string.IsNullOrWhiteSpace(key))
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (apiKeys.Count == 0)
            {
                Log("Lütfen geçerli bir Gemini API Key girin.", "Uyarı");
                SetRunning(false);
                _geminiApiKeyTextBoxes[0].Focus();
                MessageBox.Show(this, "Lütfen geçerli bir Gemini API Key girin.", "API Key gerekli", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

            if (MessageBox.Show(this, "Gemini seçildi: seçilen çeviri metinleri ve ilk girilen API anahtarı Google hizmetine gönderilir. Devam edilsin mi?", "Harici hizmet", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

            var geminiModel = _geminiModelComboBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(geminiModel))
                geminiModel = "gemini-2.5-flash";

            var geminiTranslator = new GeminiTranslator(apiKeys, geminiModel);
            geminiTranslator.Warning += warning => Log(warning,
                warning.StartsWith("Hız sınırı beklemesi", StringComparison.OrdinalIgnoreCase) ? "Bilgi" : "Uyarı");

            Log("API anahtarı kontrol ediliyor...", "Bilgi");
            var validation = await geminiTranslator.ValidateApiKeyAsync(cancellationToken);

            if (!validation.IsValid)
        {
                SetRunning(false);
                Log("[Hata] API anahtarı geçersiz. Lütfen yeni bir API Key girip tekrar deneyin.", "Hata");
                if (!string.Equals(validation.Message, "API anahtarı doğrulandı.", StringComparison.Ordinal))
                    Log(validation.Message, "Hata");

                MessageBox.Show(this, "API anahtarı geçersiz. Lütfen yeni bir API Key girip tekrar deneyin.", "API Key geçersiz", MessageBoxButtons.OK, MessageBoxIcon.Error);
                _geminiApiKeyTextBoxes[0].Focus();
                _geminiApiKeyTextBoxes[0].SelectAll();
                return;
            }

            Log("API anahtarı doğrulandı, çeviri başlatıldı.", "Bilgi");
            translator = geminiTranslator;
        }
            else
        {
            var model=SelectedModel();
            translator=CreateLocalTranslator(model);
            Log("Çeviri işlemi başlatıldı.", "Bilgi");
        }
        if (File.Exists(outputPath))
        {
            poHandler.CreateBackup(outputPath);
            Log("Mevcut çıktı backups klasörüne yedeklendi.", "Bilgi");
        }

        try
        {
            var pendingEntries = new List<TranslationEntry>();
            var memoryHits = 0;
            var skippedFilled = 0;
            var cyrillicCount = 0;

            foreach (var entry in entries)
            {
                if (PoFileHandler.ContainsCyrillic(entry.MsgStr ?? ""))
                    cyrillicCount++;
            }
            Log($"Başlangıçta tespit edilen Kiril içerikli msgstr sayısı: {cyrillicCount}", "Bilgi");

            foreach (var entry in entries)
    {
                cancellationToken.ThrowIfCancellationRequested();

                if (string.IsNullOrWhiteSpace(entry.MsgId))
                    continue;

                // Kullanıcının mevcut geçerli çevirisi, çeviri belleğinden daha önceliklidir.
                if (_skipFilled.Checked &&
                    PoFileHandler.IsTranslatedMsgStr(entry.MsgId, entry.MsgStr))
                {
                    skippedFilled++;
                    continue;
                }

                if (memory.TryGet(MemoryKey(entry), out var cachedTranslation) &&
                    PoFileHandler.IsTranslatedMsgStr(entry.MsgId, cachedTranslation) && PlaceholderProtector.SameStructure(entry.MsgId, cachedTranslation))
                {
                    entry.MsgStr = cachedTranslation;
                    memoryHits++;
                    continue;
                }

                if (!_skipFilled.Checked || TranslationPolicy.NeedsTranslation(entry))
                {
                    pendingEntries.Add(entry);
                }
            }

            if (maximumEntries > 0 && pendingEntries.Count > maximumEntries)
            {
                Log($"Maksimum kayıt sınırı uygulandı: {pendingEntries.Count} kayıttan ilk {maximumEntries} kayıt işlenecek.", "Bilgi");
                pendingEntries = pendingEntries.Take(maximumEntries).ToList();
            }

            var newlyTranslated = 0;
            var total = pendingEntries.Count;

            var totalRecordCount = poHandler.SourceRecordCount;
            var atlananKayit = skippedFilled + memoryHits;
            Log($"Okunan .po satırı: {poHandler.SourceLineCount} | Toplam çeviri birimi: {totalRecordCount} | Atlanan/dolu kayıt: {atlananKayit} | Bellekten gelen: {memoryHits} | Çevrilecek toplam: {total}", "Bilgi");

            if (total == 0)
            {
                poHandler.Write(outputPath, entries,TargetLanguage(),SourceLanguage());
                _progressBar.Value = 100;
                _statusLabel.Text = $"İşlem tamamlandı: 0 / {total} | Atlanan/dolu: {skippedFilled + memoryHits} | Bellekten: {memoryHits} | Yeni çevrilen: 0";
                Log($"İşlenecek kayıt bulunmadı. Çıktı yazıldı: {outputPath}", "Başarı");
                MessageBox.Show(this, "İşlenecek kayıt bulunmadı.", "Başarı", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var regularEntries = pendingEntries.Where(entry => !IsLongOrMultilineEntry(entry)).ToList();
            var longEntries = pendingEntries.Where(IsLongOrMultilineEntry).ToList();
            Log($"Normal batch kuyruğu: {regularEntries.Count} | Uzun/çok satırlı tekil kuyruğu: {longEntries.Count}", "Bilgi");

            for (var i = 0; i < regularEntries.Count; i += batchSize)
        {
                cancellationToken.ThrowIfCancellationRequested();

                var chunk = regularEntries.Skip(i).Take(batchSize).ToList();
                var protectors = new List<PlaceholderProtector>(chunk.Count);
                var protectedTexts = new List<LocalTranslationInput>(chunk.Count);

                foreach (var item in chunk)
    {
                    var protector = new PlaceholderProtector();
                    protectors.Add(protector);
                    protectedTexts.Add(new LocalTranslationInput(protector.Protect(item.MsgId), item.Context, item.PluralIndex));
                }

                var translatedBatch = await translator.TranslateBatchAsync(protectedTexts, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                if (translatedBatch.Count != chunk.Count)
                    throw new InvalidOperationException($"Çeviri sağlayıcısı {chunk.Count} kayıt beklerken {translatedBatch.Count} döndürdü.");

                for (var j = 0; j < chunk.Count; j++)
        {
                    var restored = protectors[j].Restore(translatedBatch[j]);
                    if (string.IsNullOrWhiteSpace(restored) || PoFileHandler.ContainsCyrillic(restored) || string.Equals(restored,chunk[j].MsgId,StringComparison.Ordinal)) throw new InvalidOperationException("Çeviri doğrulanamadı; kayıt değiştirilmedi.");
                    chunk[j].MsgStr = restored;

                    if (!string.IsNullOrWhiteSpace(restored) &&
                        !string.Equals(restored, chunk[j].MsgId, StringComparison.Ordinal))
    {
                        memory.AddOrUpdate(MemoryKey(chunk[j]), restored);
    }

                    newlyTranslated++;
    }

                memory.Save();
                poHandler.Write(outputPath, entries,TargetLanguage(),SourceLanguage());

                var processed = Math.Min(i + chunk.Count, total);
                var percent = total == 0 ? 100 : (int)(processed * 100d / total);
                _progressBar.Value = percent;
                _statusLabel.Text = $"İşleniyor: {processed} / {total} | Atlanan/dolu: {skippedFilled + memoryHits} | Bellekten: {memoryHits} | Yeni çevrilen: {newlyTranslated}";
                Log($"İlerleme: {processed} / {total} | Atlanan/dolu: {skippedFilled + memoryHits} | Bellekten: {memoryHits} | Yeni çevrilen: {newlyTranslated}", "Bilgi");
}

            // Uzun veya çok satırlı kayıtlar için tek tek çeviri
            foreach (var item in longEntries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var protector = new PlaceholderProtector();
                var translatedBatch = await translator.TranslateBatchAsync(
                    new List<LocalTranslationInput> { new(protector.Protect(item.MsgId), item.Context, item.PluralIndex) }, cancellationToken);

                if (translatedBatch.Count != 1) throw new InvalidOperationException("Çeviri yanıt sayısı hatalı.");
                {
                    var restored = protector.Restore(translatedBatch[0]);
                    if (string.IsNullOrWhiteSpace(restored) || PoFileHandler.ContainsCyrillic(restored) || string.Equals(restored,item.MsgId,StringComparison.Ordinal)) throw new InvalidOperationException("Çeviri doğrulanamadı; kayıt değiştirilmedi.");
                    item.MsgStr = restored;

                    if (!string.IsNullOrWhiteSpace(restored) &&
                        !string.Equals(restored, item.MsgId, StringComparison.Ordinal))
                        memory.AddOrUpdate(MemoryKey(item), restored);
                }

                newlyTranslated++;
                memory.Save();
                poHandler.Write(outputPath, entries,TargetLanguage(),SourceLanguage());

                var percent = total == 0 ? 100 : (int)(newlyTranslated * 100d / total);
                _progressBar.Value = percent;
                _statusLabel.Text = $"İşleniyor: {newlyTranslated} / {total} | Atlanan/dolu: {skippedFilled + memoryHits} | Bellekten: {memoryHits} | Yeni çevrilen: {newlyTranslated}";
                Log($"Uzun kayıt çevrildi: {newlyTranslated} / {total}", "Bilgi");
            }

            poHandler.Write(outputPath, entries,TargetLanguage(),SourceLanguage());
            _progressBar.Value = 100;
            _statusLabel.Text = $"Tamamlandı: {total} / {total} | Atlanan/dolu: {skippedFilled + memoryHits} | Bellekten: {memoryHits} | Yeni çevrilen: {newlyTranslated}";
            Log($"İşlem tamamlandı: {total} / {total} | Atlanan/dolu: {skippedFilled + memoryHits} | Bellekten: {memoryHits} | Yeni çevrilen: {newlyTranslated} | Çıktı: {outputPath}", "Başarı");
            MessageBox.Show(this, "Çeviri işlemi başarıyla tamamlandı.", "Başarı", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (OperationCanceledException)
        {
            try
            {
                memory.Save();
            }
            catch (Exception memoryException)
            {
                Log($"İptal öncesi çeviri belleği kaydedilemedi: {memoryException.Message}", "Hata");
            }

            if (entries is not null)
            {
                try
                {
                    poHandler.Write(outputPath, entries,TargetLanguage(),SourceLanguage());
                    Log($"İptal öncesi kısmi sonuç çıktı dosyasına yazıldı: {outputPath}", "Uyarı");
                }
                catch (Exception writeException)
                {
                    Log($"İptal öncesi kısmi sonuç yazılamadı: {writeException.Message}", "Hata");
                }
            }

            _statusLabel.Text = "İşlem kullanıcı tarafından iptal edildi.";
            Log("İşlem kullanıcı tarafından iptal edildi.", "Uyarı");
            MessageBox.Show(this, "İşlem iptal edildi.", "İptal", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            try
            {
                memory.Save();
                if (entries is not null)
                    poHandler.Write(outputPath, entries,TargetLanguage(),SourceLanguage());
                Log("Hata öncesi kısmi sonuçlar kaydedildi.", "Uyarı");
            }
            catch (Exception saveException)
            {
                Log($"Hata sonrası kısmi sonuç kaydedilemedi: {saveException.Message}", "Hata");
            }

            _statusLabel.Text = "İşlem hatayla sonlandı.";
            Log($"Hata: {ex.Message}", "Hata");
            MessageBox.Show(this, ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RestoreLatestBackup()
    {
        var poHandler = new PoFileHandler();
        var target = _outputTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(target))
        {
            Log("Geri yüklenecek hedef dosya bulunamadı.", "Uyarı");
            return;
        }

        var restored = poHandler.RestoreLatestBackup(target);
        if (!string.IsNullOrEmpty(restored))
        {
            Log($"Son yedekten geri yüklendi: {restored} -> {target}", "Bilgi");
            MessageBox.Show(this, "Son yedek geri yüklendi.", "Geri yükleme", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        else
        {
            Log("Geri yüklenecek .bak yedeği bulunamadı.", "Uyarı");
        }
    }

    private async Task RefreshModelsAsync()
    {
        var provider=_providerComboBox.SelectedItem?.ToString();int port=(int)_localPort.Value;
        string previous=_modelComboBox.Text.Trim();_refreshModelsButton.Enabled=false;_modelComboBox.Enabled=false;
        try{
            IReadOnlyList<string> names;
            if(provider=="Ollama"){
                using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseProxy=false}){Timeout=TimeSpan.FromSeconds(5),MaxResponseContentBufferSize=4*1024*1024};
                using var response=await client.GetAsync("http://127.0.0.1:11434/api/tags");response.EnsureSuccessStatusCode();using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                names=doc.RootElement.GetProperty("models").EnumerateArray().Select(x=>x.GetProperty("name").GetString()??"").Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).ToArray();
            }else names=await OpenAiCompatibleTranslator.ModelsAsync(SelectedCompatible(),port);
            if(provider!=_providerComboBox.SelectedItem?.ToString()||port!=(int)_localPort.Value)return;
            _modelComboBox.Items.Clear();_modelComboBox.Items.AddRange(names.Cast<object>().ToArray());
            _modelComboBox.Text=names.Contains(previous,StringComparer.Ordinal)?previous:names.Contains("gemma4:12b-it-q4_K_M",StringComparer.Ordinal)?"gemma4:12b-it-q4_K_M":names.FirstOrDefault()??string.Empty;
            Log($"Yerel modeller: {names.Count}; otomatik indirme yapılmadı.","Bilgi");
        }catch(Exception){if(provider==_providerComboBox.SelectedItem?.ToString()){_modelComboBox.Items.Clear();_modelComboBox.Text=provider=="Ollama"?"gemma4:12b-it-q4_K_M":string.Empty;Log("Yerel sunucuya bağlanılamadı; sunucuyu elle başlatın, portu doğrulayın.","Uyarı");}}
        finally{_refreshModelsButton.Enabled=true;_modelComboBox.Enabled=true;}
    }

    private void SetRunning(bool running)
    {
        _localPort.Enabled=!running&&_providerComboBox.SelectedItem?.ToString()!="Ollama";_sourceLanguage.Enabled=!running;_targetLanguage.Enabled=!running;_formatComboBox.Enabled=!running;_csvSource.Enabled=!running;_csvTarget.Enabled=!running;_csvSeparator.Enabled=!running;
        _startButton.Enabled = !running;
        _cancelButton.Enabled = running;
        _sourceTextBox.Enabled = !running;
        _browseButton.Enabled = !running;
        _outputTextBox.Enabled = !running;
        _saveButton.Enabled = !running;
        _memoryTextBox.Enabled = !running;
        _resetMemoryButton.Enabled = !running;
        _providerComboBox.Enabled = !running;
        _modelComboBox.Enabled = !running;
        _refreshModelsButton.Enabled = !running;
        _geminiApiKeyTextBoxes.ToList().ForEach(textBox => textBox.Enabled = !running);
        _geminiModelComboBox.Enabled = !running;
        _showGeminiApiKeyButton.Enabled = !running;
        _batchSize.Enabled = !running;
        _maximumEntries.Enabled = !running;
        _skipFilled.Enabled = !running;
        _restoreButton.Enabled = !running;

        if (!running)
            UpdateProviderControls();
    }

    private void Log(string message, string level)
    {
        var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{level}] {message}";
        _logTextBox.AppendText(line + Environment.NewLine);
        _logTextBox.SelectionStart = _logTextBox.Text.Length;
        _logTextBox.ScrollToCaret();
    }

    private static Panel MakeProviderRow(string labelText, Panel controlPanel)
    {
        var panel = new Panel { Dock = DockStyle.Fill, Height = 42 };
        controlPanel.Dock = DockStyle.Fill;
        panel.Controls.Add(controlPanel);
        return panel;
    }

    private Panel MakeGeminiProviderPanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 5,
            Height = 150
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));

        for (var i = 0; i < _geminiApiKeyTextBoxes.Length; i++)
        {
            panel.Controls.Add(new Label
            {
                Text = $"API Key {i + 1}:",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft
            }, 0, i);
            panel.Controls.Add(_geminiApiKeyTextBoxes[i], 1, i);
        }

        panel.Controls.Add(_showGeminiApiKeyButton, 2, 0);

        panel.Controls.Add(new Label
        {
            Text = "Gemini Model:",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 4);
        panel.Controls.Add(_geminiModelComboBox, 1, 4);

        return panel;
    }

    private void UpdateProviderControls()
    {
        var isOllama = _providerComboBox.SelectedItem?.ToString() is "Ollama" or "LM Studio" or "llama.cpp";
        var isGemini = string.Equals(_providerComboBox.SelectedItem?.ToString(), "Gemini", StringComparison.OrdinalIgnoreCase);

        _ollamaPanel.Visible = isOllama;
        _ollamaPanel.Enabled = isOllama;
        _geminiPanel.Visible = isGemini;
        _geminiPanel.Enabled = isGemini;

        _modelComboBox.Visible = isOllama;
        _modelComboBox.Enabled = isOllama;
        _refreshModelsButton.Visible = isOllama;
        _refreshModelsButton.Enabled = isOllama;

        foreach (var apiKeyTextBox in _geminiApiKeyTextBoxes)
        {
            apiKeyTextBox.Visible = isGemini;
            apiKeyTextBox.Enabled = isGemini;
        }

        _geminiModelComboBox.Visible = isGemini;
        _geminiModelComboBox.Enabled = isGemini;
        _showGeminiApiKeyButton.Visible = isGemini;
        _showGeminiApiKeyButton.Enabled = isGemini;
    }

    private static bool IsLongOrMultilineEntry(TranslationEntry entry)
    {
        return entry.MsgId.Contains('\n') || entry.MsgId.Length >= 300;
    }

}

