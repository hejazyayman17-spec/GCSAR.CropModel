using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using GCSAR.CropModel.Core.Database;
using GCSAR.CropModel.Core.Enums;
using GCSAR.CropModel.Core.Models;
using GCSAR.CropModel.Engine;
using GCSAR.CropModel.Sandbox;
using GCSAR.CropModel.UI.IO;

namespace GCSAR.CropModel.UI;

/// <summary>
/// واجهة WinForms تفاعلية: نموذج معاملات المحصول يُبنى ديناميكيًا من
/// CropParameterSet.ParameterNames/GetBounds() - إضافة بارامتر جديد لاحقًا في Core
/// لا يحتاج أي تعديل هنا. كل المدخلات أصبحت حقيقية وقابلة للتعديل: الموقع، التربة
/// (طبقات)، الطقس (استيراد CSV)، والري/التسميد (جدول أحداث).
/// </summary>
public class MainForm : Form
{
    /// <summary>رقم النسخة التجريبية: يظهر في عنوان النافذة وفي النتائج لتتبّع الملاحظات الواردة من الباحثين.</summary>
    public const string AppVersion = "0.9-trial";

    /// <summary>تاريخ بناء النسخة (آخر تعديل لملف البرنامج)؛ فارغ إن تعذّر.</summary>
    private static string BuildStamp()
    {
        try { return File.GetLastWriteTime(typeof(MainForm).Assembly.Location).ToString("yyyy-MM-dd"); }
        catch { return "—"; }
    }

    private CropParameters _workingCrop;
    private CropParameterSet _parameterSet;
    private double[] _currentValues;
    private (double Min, double Max)[] _bounds;
    private CropFamily _cropFamily = CropFamily.ForageMaize;
    private Panel _cropParamsHost = null!;
    private TabControl _outerTabs = null!;
    private ComboBox _cropTypeCombo = null!;

    private CheckBox _laiOverrideCheck = null!;
    private TrackBar _laiOverrideTrack = null!;
    private Label _laiOverrideValueLabel = null!;
    private TextBox _resultsBox = null!;
    private SimulationResult? _lastExportableResult;
    private SimulationResult? _lastOptimalResult;
    private Button _exportButton = null!;

    // موقع وتاريخ البذار
    private NumericUpDown _latitudeNumeric = null!;
    private NumericUpDown _elevationNumeric = null!;
    private DateTimePicker _sowingDatePicker = null!;

    // التربة (طبقات قابلة للتعديل)
    private BindingList<SoilLayer> _soilLayers = null!;
    private DataGridView _soilGrid = null!;

    // الطقس (استيراد CSV، مع رجوع لبيانات SampleData التوضيحية إن لم يُستورَد شيء)
    private List<WeatherRecord>? _importedWeather;
    private Label _weatherStatusLabel = null!;

    // الري والتسميد (أحداث قابلة للتعديل)
    private BindingList<ManagementEvent> _managementEvents = null!;
    private DataGridView _managementGrid = null!;

    // مشاهدات حقلية (لمقارنة الأطوار المُتنبَّأ بها بالمُشاهَدة فعليًا)
    private BindingList<PhenologyObservation> _phenologyObservations = null!;
    private DataGridView _phenologyGrid = null!;

    // الرسوم البيانية
    private Chart _laiChart = null!;
    private Chart _biomassChart = null!;
    private Chart _stressChart = null!;
    private Chart _waterBalanceChart = null!;
    private Chart _weatherChart = null!;
    private CheckBox _showTempCheck = null!;
    private CheckBox _showEt0Check = null!;
    private Label _chartsPlaceholder = null!;
    private SoilProfile? _lastSoilForCharts;

    public MainForm()
    {
        _workingCrop = SampleData.BuildCropParameters();
        _parameterSet = new CropParameterSet(_workingCrop, _cropFamily);
        _currentValues = _parameterSet.GetValues();
        _bounds = _parameterSet.GetBounds();
        _soilLayers = new BindingList<SoilLayer>(SampleData.BuildSoilProfile().Layers);
        _managementEvents = new BindingList<ManagementEvent>(SampleData.BuildManagement());
        _phenologyObservations = new BindingList<PhenologyObservation>(new List<PhenologyObservation>
        {
            new() { Stage = GrowthStage.Emergence, ObservedDate = SampleData.SowingDate },
            new() { Stage = GrowthStage.Vegetative, ObservedDate = SampleData.SowingDate },
            new() { Stage = GrowthStage.Flowering, ObservedDate = SampleData.SowingDate },
            new() { Stage = GrowthStage.GrainFilling, ObservedDate = SampleData.SowingDate },
            new() { Stage = GrowthStage.Maturity, ObservedDate = SampleData.SowingDate }
        });

        Text = $"🌾 GCSAR.CropModel {AppVersion} (نسخة تجريبية) — د. أيمن حجازي - محاكاة تفاعلية";
        // بذر الأصناف المرجعية عند أول تشغيل (إن كانت قاعدة البيانات فارغة)
        SeedReferenceVarieties();
        Width = 1100;
        Height = 900;
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        RightToLeft = RightToLeft.Yes;
        RightToLeftLayout = true;
        Font = Theme.BodyFont;
        BackColor = Theme.Background;
        MinimumSize = new Size(960, 650);

        BuildUi();
    }

    private void BuildUi()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        Controls.Add(root);

        var sidebar = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.PrimaryDark,
            Padding = new Padding(16, 18, 12, 16)
        };

        var sidebarLayout = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = false,
            BackColor = Theme.PrimaryDark,
            Padding = new Padding(0, 0, 0, 0),
            AutoSize = false,
            RightToLeft = RightToLeft.Yes
        };

        var brand = new Label
        {
            Text = "GCSAR",
            AutoSize = true,
            Font = new Font("Segoe UI", 18f, FontStyle.Bold),
            ForeColor = Color.White,
            Margin = new Padding(0, 0, 0, 4)
        };
        var subtitle = new Label
        {
            Text = "CropModel Console",
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(200, 255, 255, 255),
            Margin = new Padding(0, 0, 0, 18)
        };

        sidebarLayout.Controls.Add(brand);
        sidebarLayout.Controls.Add(subtitle);

        // أزرار الشريط الجانبي: بطاقة مرسومة يدوياً (CardButton) بسطر واحد: رمز + اسم القسم
        // (النسخة السابقة كانت تعرض الرمز وحده لأن السطر الثاني من النص يُقصّ داخل الزر)
        Button navButton(string text, string hint, int pageIndex)
        {
            var btn = new CardButton
            {
                Title = $"{text}  {hint}",
                Width = 188,
                Height = 48,
                NormalBack = ColorTranslator.FromHtml("#137050"),
                HoverBack = ColorTranslator.FromHtml("#1B8A64"),
                EdgeColor = ColorTranslator.FromHtml("#2E9170"),
                TitleColor = Color.White,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 10)
            };
            btn.Click += (s, e) => _outerTabs.SelectedIndex = pageIndex;
            return btn;
        }

        sidebarLayout.Controls.Add(navButton("🏠", "البداية", 0));
        sidebarLayout.Controls.Add(navButton("🌍", "المناخ", 5));
        sidebarLayout.Controls.Add(navButton("🌱", "الأصناف", 4));
        sidebarLayout.Controls.Add(navButton("📊", "المخرجات", 3));
        sidebarLayout.Controls.Add(navButton("⚙️", "معاملات المحصول", 2));
        sidebarLayout.Controls.Add(navButton("📥", "المدخلات", 1));

        sidebar.Controls.Add(sidebarLayout);
        root.Controls.Add(sidebar, 0, 0);

        var rightPanel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.SurfaceLight,
            Padding = new Padding(12, 12, 12, 12),
            AutoScroll = true
        };

        var rightStack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Theme.SurfaceLight,
            Padding = new Padding(8),
            AutoSize = false,
            AutoScroll = true
        };
        rightStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rightStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightStack.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        rightStack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var rightHeader = new Label
        {
            Text = "ملخص المحاكاة",
            AutoSize = true,
            Font = new Font("Segoe UI", 15f, FontStyle.Bold),
            ForeColor = Theme.PrimaryDark,
            Margin = new Padding(0, 0, 0, 12),
            Dock = DockStyle.Fill
        };

        var simOptions = BuildSimulationOptionsContent();
        simOptions.Dock = DockStyle.Fill;
        simOptions.Margin = new Padding(0, 0, 0, 8);

        var runButton = BuildRunButton();
        runButton.Dock = DockStyle.Fill;
        runButton.Margin = new Padding(0, 0, 0, 8);

        var resultsBox = BuildResultsBox();
        resultsBox.Dock = DockStyle.Fill;
        resultsBox.Margin = new Padding(0, 0, 0, 0);

        rightStack.Controls.Add(rightHeader, 0, 0);
        rightStack.Controls.Add(runButton, 0, 1);
        rightStack.Controls.Add(resultsBox, 0, 2);
        rightPanel.Controls.Add(rightStack);
        root.Controls.Add(rightPanel, 2, 0);

        var centerPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, BackColor = Theme.Background };
        centerPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        centerPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        centerPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        centerPanel.Controls.Add(BuildHeaderBanner(), 0, 0);
        centerPanel.Controls.Add(BuildCropTypeSelector(), 0, 1);

        var outerTabs = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            Padding = new Point(10, 8),
            Multiline = false,
            SizeMode = TabSizeMode.Normal,
            BackColor = Theme.Background,
            Alignment = TabAlignment.Top,
            Appearance = TabAppearance.FlatButtons,
            RightToLeft = RightToLeft.Yes,
            DrawMode = TabDrawMode.OwnerDrawFixed
        };
        outerTabs.DrawItem += PaintTabHeader;
        _outerTabs = outerTabs;

        var inputsInner = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 11f),
            Padding = new Point(10, 8),
            BackColor = Theme.Background,
            RightToLeft = RightToLeft.Yes,
            Alignment = TabAlignment.Top,
            DrawMode = TabDrawMode.OwnerDrawFixed,
            ItemSize = new Size(170, 38),
            Multiline = true,
            Appearance = TabAppearance.FlatButtons,
            SizeMode = TabSizeMode.Fixed
        };
        inputsInner.DrawItem += PaintTabHeader;
        _cropParamsHost = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Theme.Background };
        _cropParamsHost.Controls.Add(BuildCropParametersTabContent());
        inputsInner.TabPages.Add(BuildTabPage("⚙️ معاملات المحصول", _cropParamsHost));
        inputsInner.TabPages.Add(BuildTabPage("📅 مشاهدات حقلية", BuildPhenologyObservationsSection()));
        inputsInner.TabPages.Add(BuildTabPage("💧 الري والتسميد", BuildManagementSection()));
        inputsInner.TabPages.Add(BuildTabPage("🌦 الطقس", BuildWeatherSection()));
        inputsInner.TabPages.Add(BuildTabPage("🌱 التربة", BuildSoilSection()));
        inputsInner.TabPages.Add(BuildTabPage("📍 الموقع والتاريخ", BuildSiteSection()));
        var inputsPage = new TabPage("📥 المدخلات") { BackColor = Theme.Background };
        inputsPage.Controls.Add(inputsInner);

        var simulationPage = new TabPage("▶️ المحاكاة") { BackColor = Theme.Background };
        var simulationScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(24), BackColor = Theme.Background };
        simulationScroll.Controls.Add(BuildSimulationOptionsContent());
        simulationPage.Controls.Add(simulationScroll);

        var outputsInner = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 11f),
            Padding = new Point(10, 8),
            BackColor = Theme.Background,
            RightToLeft = RightToLeft.Yes,
            Alignment = TabAlignment.Top,
            DrawMode = TabDrawMode.OwnerDrawFixed,
            ItemSize = new Size(300, 38),
            Appearance = TabAppearance.FlatButtons,
            SizeMode = TabSizeMode.Fixed
        };
        outputsInner.DrawItem += PaintTabHeader;
        outputsInner.TabPages.Add(BuildTabPage("⚖️ مقارنة السيناريوهات الأربعة", BuildScenarioComparisonSection()));
        outputsInner.TabPages.Add(BuildTabPage("📊 رسوم بيانية", BuildChartsSection()));
        var outputsPage = new TabPage("📊 المخرجات") { BackColor = Theme.Background };
        outputsPage.Controls.Add(outputsInner);

        var cultivarPage = new TabPage("🌱 الأصناف") { BackColor = Theme.Background };
        var cultivarScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(24), BackColor = Theme.Background };
        cultivarScroll.Controls.Add(BuildCultivarLibrarySection());
        cultivarPage.Controls.Add(cultivarScroll);

        var climatePage = new TabPage("🌍 المناخ") { BackColor = Theme.Background };
        var climateScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(24), BackColor = Theme.Background };
        climateScroll.Controls.Add(BuildClimateScenarioSection());
        climatePage.Controls.Add(climateScroll);

        var dashboardPage = new TabPage("🏠 البداية") { BackColor = Theme.Background };
        dashboardPage.Controls.Add(BuildDashboardSection(inputsPage, simulationPage, outputsPage));

        outerTabs.TabPages.Add(climatePage);
        outerTabs.TabPages.Add(cultivarPage);
        outerTabs.TabPages.Add(outputsPage);
        outerTabs.TabPages.Add(simulationPage);
        outerTabs.TabPages.Add(inputsPage);
        outerTabs.TabPages.Add(dashboardPage);
        outerTabs.SelectedIndex = outerTabs.TabPages.Count - 1;

        centerPanel.Controls.Add(outerTabs, 0, 2);
        root.Controls.Add(centerPanel, 1, 0);
    }

    /// <summary>يغلّف محتوى أي قسم داخل تبويب مستقل، مع تمرير رأسي تلقائي إن طال المحتوى</summary>
    private static void PaintTabHeader(object? sender, DrawItemEventArgs e)
    {
        if (sender is not TabControl tab || e.Index < 0)
        {
            return;
        }

        var page = tab.TabPages[e.Index];
        var selected = e.Index == tab.SelectedIndex;
        var bounds = e.Bounds;
        var baseFont = e.Font ?? SystemFonts.MenuFont;

        // خلفية شريط التبويبات بلون الصفحة (لا لون داكن قديم يظهر بين الأزرار)
        using (var gapBrush = new SolidBrush(Theme.Background))
            e.Graphics.FillRectangle(gapBrush, bounds);

        // زر التبويب: المحدَّد أزرق الهوية بنص أبيض (تباين عالٍ) وشريط ذهبي سفلي؛ غير المحدَّد أبيض بحد ناعم
        var button = new Rectangle(bounds.X + 3, bounds.Y + 3, bounds.Width - 6, bounds.Height - 6);
        using (var fillBrush = new SolidBrush(selected ? Theme.Primary : Theme.SurfaceLight))
            e.Graphics.FillRectangle(fillBrush, button);
        using (var borderPen = new Pen(selected ? Theme.Primary : Theme.BorderSoft, 1f))
            e.Graphics.DrawRectangle(borderPen, new Rectangle(button.X, button.Y, button.Width - 1, button.Height - 1));
        if (selected)
        {
            using var accentBrush = new SolidBrush(Theme.Accent);
            e.Graphics.FillRectangle(accentBrush, new Rectangle(button.X, button.Bottom - 4, button.Width, 4));
        }

        // TextRenderer (GDI) بدل DrawString (GDI+): يستبدل الخط تلقائياً للرموز التعبيرية (Segoe UI Emoji)
        // فلا تظهر مربعات فارغة، ويطبّق اتجاه RTL بشكل صحيح
        using var textFont = new Font(baseFont.FontFamily, baseFont.Size, selected ? FontStyle.Bold : FontStyle.Regular);
        var textArea = new Rectangle(button.X + 4, button.Y, button.Width - 8, button.Height - (selected ? 4 : 0));
        TextRenderer.DrawText(e.Graphics, page.Text, textFont, textArea, selected ? Color.White : Theme.TextPrimary,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
            | TextFormatFlags.NoPadding | TextFormatFlags.RightToLeft | TextFormatFlags.SingleLine);
    }

    private Control BuildHeaderBanner()
    {
        var banner = new Panel { Dock = DockStyle.Top, Height = 88, BackColor = Theme.Primary };

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(20, 8, 20, 8) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var logo = new Label
        {
            Text = "🌾",
            AutoSize = true,
            Font = new Font("Segoe UI", 26f),
            ForeColor = Color.White,
            Margin = new Padding(0, 0, 14, 0)
        };

        var titleStack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0, 4, 0, 0) };
        var title = new Label
        {
            Text = "GCSAR.CropModel  —  د. أيمن حجازي",
            AutoSize = true,
            Font = new Font("Segoe UI", 15f, FontStyle.Bold),
            ForeColor = Color.White
        };
        var subtitle = new Label
        {
            Text = "نموذج محاكاة نمو المحاصيل - الهيئة العامة للبحوث العلمية الزراعية",
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = ColorTranslator.FromHtml("#dff0e8")
        };
        titleStack.Controls.Add(title);
        titleStack.Controls.Add(subtitle);

        layout.Controls.Add(logo, 0, 0);
        layout.Controls.Add(titleStack, 1, 0);
        banner.Controls.Add(layout);
        return banner;
    }

    private Control BuildCropTypeSelector()
    {
        var wrapper = new Panel
        {
            Dock = DockStyle.Top,
            Height = 60,
            Padding = new Padding(16, 10, 16, 8),
            BackColor = Theme.SurfaceLight,
            BorderStyle = BorderStyle.FixedSingle
        };
        wrapper.Paint += (s, e) =>
        {
            using var accentPen = new Pen(Color.FromArgb(199, 249, 204), 2f);
            e.Graphics.DrawRectangle(accentPen, new Rectangle(1, 1, wrapper.Width - 3, wrapper.Height - 3));
        };

        var layout = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            AutoSize = false,
            RightToLeft = RightToLeft.Yes
        };

        var label = new Label
        {
            Text = "نوع المحصول:",
            AutoSize = true,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            ForeColor = Theme.PrimaryDark,
            Margin = new Padding(0, 8, 10, 0)
        };

        _cropTypeCombo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 350,
            Font = new Font("Segoe UI", 11f)
        };
        _cropTypeCombo.Items.Add("🌽 ذرة حبوب متوسطة (افتراضي — 80-150 كغ N/هـ)");
        _cropTypeCombo.Items.Add("🌽 ذرة حبوب مبكرة (60-80 كغ N/هـ، موسم 90-100 يوم)");
        _cropTypeCombo.Items.Add("🌽 ذرة حبوب متأخرة (90-150 كغ N/هـ، موسم 120-140 يوم)");
        _cropTypeCombo.Items.Add("🌽 ذرة علفية (سيلاج — تُحصَد عند R4-R5)");
        _cropTypeCombo.Items.Add("🌽 ذرة حلوة (تُحصَد عند R3 لبني)");
        _cropTypeCombo.Items.Add("🌽 ذرة بيضاء (بروتين أعلى، GNC=0.016)");
        _cropTypeCombo.Items.Add("🌾 قمح قاسي شتوي (Durum — شام 7، شام 9)");
        _cropTypeCombo.Items.Add("🌾 قمح قاسي — معايرة حقلية (سلمية 2016-2018)");
        _cropTypeCombo.Items.Add("🌾 قمح طري شتوي (Bread Wheat)");
        _cropTypeCombo.Items.Add("🌾 شعير شتوي (Winter Barley)");
        _cropTypeCombo.SelectedIndex = 0; // قبل ربط الحدث عمدًا - يمنع إطلاقه أثناء البناء الأولي (حين _resultsBox لا يزال null)
        _cropTypeCombo.SelectedIndexChanged += CropTypeCombo_SelectedIndexChanged;

        var hint = new Label
        {
            Text = "  (معايرة الصنف تحديدًا تتم عبر أشرطة تبويب \"معاملات المحصول\")",
            AutoSize = true,
            Font = Theme.SmallFont,
            ForeColor = Theme.TextSecondary,
            Margin = new Padding(4, 10, 0, 0)
        };

        layout.Controls.Add(hint);
        layout.Controls.Add(_cropTypeCombo);
        layout.Controls.Add(label);
        wrapper.Controls.Add(layout);
        return wrapper;
    }

    private void CropTypeCombo_SelectedIndexChanged(object? sender, EventArgs e)
    {
        int idx = _cropTypeCombo.SelectedIndex;
        _cropFamily = idx >= 6 ? CropFamily.Wheat : CropFamily.ForageMaize;

        _workingCrop = idx switch
        {
            0 => SampleData.BuildCropParameters(),                  // ذرة حبوب متوسطة
            1 => SampleData.BuildEarlyMaizeCropParameters(),        // مبكرة
            2 => SampleData.BuildLateMaizeCropParameters(),         // متأخرة
            3 => SampleData.BuildSilageMaizeCropParameters(),       // علفية
            4 => SampleData.BuildSweetCornCropParameters(),         // حلوة
            5 => SampleData.BuildWhiteMaizeCropParameters(),        // بيضاء
            6 => SampleData.BuildDurumWheatCropParameters(),        // قمح قاسي
            7 => SampleData.BuildBreadWheatCropParameters(),        // قمح طري
            8 => SampleData.BuildBarleyCropParameters(),            // شعير
            9 => SampleData.BuildSham7WheatCropParameters(),          // شام 7 معايَر
            _ => SampleData.BuildCropParameters()
        };

        _parameterSet = new CropParameterSet(_workingCrop, _cropFamily);
        _currentValues = _parameterSet.GetValues();
        _bounds = _parameterSet.GetBounds();

        // اقتراح تاريخ بذار مناسب للقمح (شتوي) فقط إن كان التاريخ الحالي لا يزال
        // الافتراضي الصيفي غير المُعدَّل (لا نُبدِّل تاريخًا عدّله الباحث يدويًا بنفسه)
        if (_cropFamily == CropFamily.Wheat && idx >= 6 && _sowingDatePicker.Value.Date == SampleData.SowingDate.Date)
        {
            _sowingDatePicker.Value = new DateTime(2024, 12, 1); // ✅ تاريخ حقيقي مؤكَّد من الباحث (بداية ديسمبر لأغلب مزارعي سوريا)
        }

        // إعادة بناء تبويب معاملات المحصول بالكامل بالحدود والقيم الجديدة المناسبة
        // لعائلة المحصول المختارة - أبسط وأضمن من محاولة تحديث كل شريط يدويًا
        _cropParamsHost.Controls.Clear();
        _cropParamsHost.Controls.Add(BuildCropParametersTabContent());

        _resultsBox.Text = $"تم التبديل إلى: {_cropTypeCombo.Text}. راجع تبويب \"معاملات المحصول\" للحدود الجديدة، ثم اضغط \"تشغيل المحاكاة\".";
        _exportButton.Enabled = false;
        _lastExportableResult = null;
    }

    private static TabPage BuildTabPage(string title, Control content)
    {
        var page = new TabPage(title) { BackColor = Theme.Background };
        var scrollPanel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(24), BackColor = Theme.Background };

        var contentHost = new Panel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Theme.Background,
            Padding = new Padding(0)
        };

        content.Dock = DockStyle.Top;
        content.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        contentHost.Controls.Add(content);
        scrollPanel.Controls.Add(contentHost);

        // نُبقي المحتوى داخل حاوية ثابتة ومُحدَّدة العرض، حتى لا يمتدّ خارج شاشة
        // الشاشة الرئيسية عند تنويع صفحات التبويب أو تغيير حجم النافذة.
        void CenterContent()
        {
            int maxWidth = Math.Min(920, Math.Max(620, scrollPanel.ClientSize.Width - 80));
            contentHost.Width = Math.Min(maxWidth, Math.Max(content.Width, 620));
            int x = Math.Max(0, (scrollPanel.ClientSize.Width - contentHost.Width) / 2);
            contentHost.Location = new Point(x, contentHost.Location.Y);
        }

        scrollPanel.Resize += (s, e) => CenterContent();
        scrollPanel.HandleCreated += (s, e) => CenterContent();

        page.Controls.Add(scrollPanel);
        return page;
    }

    private Control BuildCropParametersTabContent()
    {
        var wrapper = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };

        wrapper.Controls.Add(BuildSectionTitle("معاملات المحصول (اسحب الأشرطة ضمن الحدود المسموحة)"));

        var names = _parameterSet.ParameterNames;
        Control RowByName(string name)
        {
            int idx = names.ToList().IndexOf(name);
            return idx >= 0 ? BuildParameterRow(idx, name) : new Panel { Height = 0 };
        }

        Label SubHeader(string text) => new()
        {
            Text = text,
            AutoSize = true,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold | FontStyle.Underline),
            ForeColor = Theme.PrimaryDark,
            Margin = new Padding(0, 14, 0, 6)
        };

        // نفس تجميع "مراحل التوليف" الخمس الموثَّقة في زر "؟" لكل معامل - فصل
        // بصري يعكس نفس المنطق العلمي، لا ترتيبًا اعتباطيًا
        wrapper.Controls.Add(SubHeader("المرحلة ١: الأطوار الفينولوجية — ابدأ هنا (من تواريخ الأطوار المُشاهَدة، أي معاملة)"));
        wrapper.Controls.Add(RowByName("BaseTemperatureC"));
        wrapper.Controls.Add(RowByName("GDD_Emergence"));
        wrapper.Controls.Add(RowByName("GDD_Vegetative"));
        wrapper.Controls.Add(RowByName("GDD_Flowering"));
        wrapper.Controls.Add(RowByName("GDD_GrainFilling"));
        wrapper.Controls.Add(RowByName("GDD_Maturity"));

        wrapper.Controls.Add(SubHeader("المرحلة ٢: تأسيس الغطاء الورقي (معاملة بلا إجهاد)"));
        wrapper.Controls.Add(RowByName("SLA"));
        wrapper.Controls.Add(RowByName("SeedlingBiomass"));

        wrapper.Controls.Add(SubHeader("المرحلة ٣: ميكانيكا اعتراض الضوء (معاملة بلا إجهاد)"));
        wrapper.Controls.Add(RowByName("k_ext"));

        wrapper.Controls.Add(SubHeader("المرحلة ٤: كفاءة النمو (معاملة بلا إجهاد)"));
        wrapper.Controls.Add(RowByName("RUE"));
        wrapper.Controls.Add(RowByName("WUE_star"));

        wrapper.Controls.Add(SubHeader("المرحلة ٥: استجابة الإجهاد (تحتاج معاملات مجهَدة)"));
        wrapper.Controls.Add(RowByName("Ncrit_slope"));
        wrapper.Controls.Add(RowByName("MaxRootDepth"));

        wrapper.Controls.Add(SubHeader("المرحلة ٦: التحويل النهائي إلى غلة (معاملة بلا إجهاد)"));
        wrapper.Controls.Add(RowByName("HarvestIndex"));

        wrapper.Controls.Add(SubHeader("⚠️ خارج ترتيب توليف الصنف - خاصية بيئية شبه ثابتة"));
        wrapper.Controls.Add(RowByName("ToptLow"));
        wrapper.Controls.Add(RowByName("ToptHigh"));
        wrapper.Controls.Add(RowByName("TmaxThreshold"));

        wrapper.Controls.Add(BuildLaiOverrideSection());
        return wrapper;
    }

    private static void ApplyGridTheme(DataGridView grid)
    {
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Primary;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        grid.ColumnHeadersHeight = 34;
        grid.DefaultCellStyle.Font = new Font("Segoe UI", 10f);
        grid.RowTemplate.Height = 28;
        grid.BackgroundColor = Theme.SurfaceLight;
        grid.GridColor = Theme.BorderSoft;
        grid.BorderStyle = BorderStyle.FixedSingle;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Theme.Background;
        grid.RowHeadersDefaultCellStyle.BackColor = Theme.SurfaceLight;
    }

    private static Button SmallActionButton(string text)
    {
        return new Button
        {
            Text = text,
            AutoSize = true,
            Margin = new Padding(0, 6, 8, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.SurfaceLight,
            ForeColor = Theme.PrimaryDark,
            Padding = new Padding(6, 2, 6, 2),
            Cursor = Cursors.Hand,
            FlatAppearance = { BorderColor = Theme.BorderSoft }
        };
    }

    private Label BuildSectionTitle(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Font = Theme.SectionFont,
        ForeColor = Theme.PrimaryDark,
        Margin = new Padding(0, 18, 0, 14)
    };

    private Control BuildSiteSection()
    {
        var site = SampleData.BuildSiteLocation();

        var layout = new TableLayoutPanel { ColumnCount = 4, AutoSize = true, Width = 660, Margin = new Padding(0, 0, 0, 6) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        layout.Controls.Add(new Label { Text = "خط العرض (°)", AutoSize = true, TextAlign = ContentAlignment.MiddleRight }, 0, 0);
        _latitudeNumeric = new NumericUpDown
        {
            Minimum = -90, Maximum = 90, DecimalPlaces = 2, Increment = 0.1M,
            Value = (decimal)site.LatitudeDegrees, Width = 90, RightToLeft = RightToLeft.No
        };
        layout.Controls.Add(_latitudeNumeric, 1, 0);

        layout.Controls.Add(new Label { Text = "الارتفاع (م)", AutoSize = true, TextAlign = ContentAlignment.MiddleRight }, 2, 0);
        _elevationNumeric = new NumericUpDown
        {
            Minimum = -500, Maximum = 5000, DecimalPlaces = 0, Increment = 10,
            Value = (decimal)site.ElevationM, Width = 90, RightToLeft = RightToLeft.No
        };
        layout.Controls.Add(_elevationNumeric, 3, 0);

        var dateRow = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Width = 660, Margin = new Padding(0, 8, 0, 0) };
        dateRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        dateRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        dateRow.Controls.Add(new Label { Text = "تاريخ البذار", AutoSize = true, TextAlign = ContentAlignment.MiddleRight }, 0, 0);
        _sowingDatePicker = new DateTimePicker
        {
            Value = SampleData.SowingDate, Format = DateTimePickerFormat.Short,
            Width = 150, RightToLeft = RightToLeft.No
        };
        dateRow.Controls.Add(_sowingDatePicker, 1, 0);

        var wrapper = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
        wrapper.Controls.Add(layout);
        wrapper.Controls.Add(dateRow);
        return wrapper;
    }

    private Control BuildSoilSection()
    {
        _soilGrid = new DataGridView
        {
            DataSource = _soilLayers,
            Width = 660,
            Height = 140,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            RightToLeft = RightToLeft.No // شبكة بيانات رقمية بحتة - أوضح بدون انعكاس
        };

        // إعادة تسمية الأعمدة المولَّدة تلقائيًا من أسماء خصائص SoilLayer إلى نصوص عربية مفهومة
        void Rename(string col, string text)
        {
            if (_soilGrid.Columns.Contains(col)) _soilGrid.Columns[col]!.HeaderText = text;
        }
        Rename(nameof(SoilLayer.ThicknessCm), "السماكة (سم)");
        Rename(nameof(SoilLayer.FieldCapacity), "السعة الحقلية");
        Rename(nameof(SoilLayer.WiltingPoint), "الذبول الدائم");
        Rename(nameof(SoilLayer.BulkDensityGCm3), "الكثافة الظاهرية");
        Rename(nameof(SoilLayer.InitialWaterContent), "الرطوبة الابتدائية");
        Rename(nameof(SoilLayer.InitialNitrateKgHa), "نترات ابتدائية (كغ/هـ)");
        Rename(nameof(SoilLayer.DailyMineralizationKgNHaPerDay), "تمعدن يومي (كغ N/هـ/يوم)");

        ApplyGridTheme(_soilGrid);

        var addButton = SmallActionButton("➕ إضافة طبقة");
        addButton.Click += (s, e) => _soilLayers.Add(new SoilLayer
        {
            ThicknessCm = 30, FieldCapacity = 0.30, WiltingPoint = 0.15,
            BulkDensityGCm3 = 1.3, InitialWaterContent = 0.20, InitialNitrateKgHa = 10
        });

        var removeButton = SmallActionButton("🗑 حذف الطبقة الأخيرة");
        removeButton.Click += (s, e) =>
        {
            if (_soilLayers.Count > 1) _soilLayers.RemoveAt(_soilLayers.Count - 1);
        };

        var buttonRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true };
        buttonRow.Controls.Add(addButton);
        buttonRow.Controls.Add(removeButton);

        var wrapper = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
        wrapper.Controls.Add(_soilGrid);
        wrapper.Controls.Add(buttonRow);

        // ===== معاملات تمعدن الأزوت (Soltani-Sinclair 2012) =====
        wrapper.Controls.Add(new Label
        {
            Text = "معاملات تمعدن الأزوت (تؤثر على استجابة N للتسميد):",
            AutoSize = true,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Theme.PrimaryDark,
            Margin = new Padding(0, 10, 0, 4)
        });

        var nOrgRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, Margin = new Padding(0, 2, 0, 2) };
        nOrgRow.Controls.Add(new Label { Text = "N العضوي في التربة NORGP (٪) — OM٪ ÷ 14:", AutoSize = true, Margin = new Padding(0, 5, 8, 0) });
        _soilNOrgNumeric = new NumericUpDown { Minimum = 0, Maximum = 2, DecimalPlaces = 3, Increment = 0.01m, Value = 0.21m, Width = 80 };
        _soilNOrgNumeric.ValueChanged += (s, e) => _soilProfile.SoilOrganicNPercent = (double)_soilNOrgNumeric.Value;
        nOrgRow.Controls.Add(_soilNOrgNumeric);
        wrapper.Controls.Add(nOrgRow);

        var fminRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, Margin = new Padding(0, 2, 0, 2) };
        fminRow.Controls.Add(new Label { Text = "نسبة N القابل للتمعدن FMIN — (0=بلا تمعدن، 0.15=كامل):", AutoSize = true, Margin = new Padding(0, 5, 8, 0) });
        _soilFminNumeric = new NumericUpDown { Minimum = 0, Maximum = 0.5m, DecimalPlaces = 3, Increment = 0.01m, Value = 0.10m, Width = 80 };
        _soilFminNumeric.ValueChanged += (s, e) => _soilProfile.FractionMineralizableN = (double)_soilFminNumeric.Value;
        fminRow.Controls.Add(_soilFminNumeric);
        wrapper.Controls.Add(fminRow);

        // تقدير حي لتمعدن الموسم: هذان المعاملان أشد ما يؤثر في الغلة، فنُظهر أثرهما فوراً.
        // الرصيد القابل للتمعدن = NORGP% × كتلة أول 30 سم × FMIN؛ ويتحرر منه ≈ 25% في موسم شتاء-ربيع
        // بسبب حساسية الحرارة (Arrhenius) والرطوبة في معادلات Sinclair-Muchow.
        _mineralizationHint = new Label
        {
            AutoSize = true, MaximumSize = new Size(680, 0),
            Margin = new Padding(0, 4, 0, 4), ForeColor = Theme.TextPrimary
        };
        wrapper.Controls.Add(_mineralizationHint);
        _soilNOrgNumeric.ValueChanged += (s, e) => UpdateMineralizationHint();
        _soilFminNumeric.ValueChanged += (s, e) => UpdateMineralizationHint();
        UpdateMineralizationHint();

        return wrapper;
    }

    /// <summary>تقدير تمعدن الموسم ومراجعة معقولية NORGP وFMIN (قيم خارج المجال تضخّم الغلة بلا أساس).</summary>
    private void UpdateMineralizationHint()
    {
        double norgp = (double)_soilNOrgNumeric.Value;           // %
        double fmin = (double)_soilFminNumeric.Value;
        double bd = _soilProfile.Layers.Count > 0 ? _soilProfile.Layers[0].BulkDensityGCm3 : 1.3;
        double poolKgHa = norgp / 100.0 * 30.0 * bd * 1000.0 * 10.0 * fmin; // g/m2 -> kg/ha (×10)
        double seasonKgHa = poolKgHa * 0.25;
        double omPercent = norgp * 14.0;

        var warns = new List<string>();
        if (fmin > 0.15) warns.Add("FMIN أعلى من 0.15 (الحد الأقصى المعقول)");
        if (omPercent > 4.0) warns.Add($"NORGP يقابل مادة عضوية {omPercent:F1}٪ (أعلى من 4٪، غير مألوف في الترب شبه الجافة)");
        if (seasonKgHa > 50) warns.Add("التمعدن المقدَّر يفوق 50 كغ N/هـ في الموسم، وهو مرتفع");

        _mineralizationHint.Text =
            $"المادة العضوية المقابلة ≈ {omPercent:F1}٪ | رصيد N القابل للتمعدن ≈ {poolKgHa:F0} كغ/هـ | " +
            $"التمعدن المتوقع في الموسم ≈ {seasonKgHa:F0} كغ N/هـ (المعتاد 10–35)" +
            (warns.Count > 0 ? Environment.NewLine + "⚠️ " + string.Join(" | ", warns) : "");
        _mineralizationHint.ForeColor = warns.Count > 0 ? Color.Firebrick : Theme.TextPrimary;
    }

    private Control BuildPhenologyObservationsSection()
    {
        _phenologyGrid = new DataGridView
        {
            DataSource = _phenologyObservations,
            AutoGenerateColumns = false,
            Width = 660,
            Height = 160,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            RightToLeft = RightToLeft.No
        };

        var stageColumn = new DataGridViewComboBoxColumn
        {
            DataPropertyName = nameof(PhenologyObservation.Stage),
            HeaderText = "الطور",
            DataSource = Enum.GetValues(typeof(GrowthStage))
        };
        _phenologyGrid.Columns.Add(stageColumn);

        _phenologyGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(PhenologyObservation.ObservedDate),
            HeaderText = "التاريخ المُشاهَد حقليًا",
            DefaultCellStyle = new DataGridViewCellStyle { Format = "yyyy-MM-dd" }
        });

        var stageHelpColumn = new DataGridViewButtonColumn
        {
            HeaderText = "؟",
            Text = "؟",
            UseColumnTextForButtonValue = true,
            Width = 34,
            FlatStyle = FlatStyle.Flat
        };
        _phenologyGrid.Columns.Add(stageHelpColumn);
        _phenologyGrid.CellContentClick += PhenologyGrid_CellContentClick;

        ApplyGridTheme(_phenologyGrid);

        var addButton = SmallActionButton("➕ إضافة مشاهدة");
        addButton.Click += (s, e) => _phenologyObservations.Add(new PhenologyObservation
        {
            Stage = GrowthStage.Vegetative,
            ObservedDate = _sowingDatePicker.Value
        });

        var removeButton = SmallActionButton("🗑 حذف المشاهدة الأخيرة");
        removeButton.Click += (s, e) =>
        {
            if (_phenologyObservations.Count > 0)
                _phenologyObservations.RemoveAt(_phenologyObservations.Count - 1);
        };

        var buttonRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true };
        buttonRow.Controls.Add(addButton);
        buttonRow.Controls.Add(removeButton);

        var helpLabel = new Label
        {
            Text = "أدخل التاريخ الحقيقي الذي لاحظت فيه دخول كل طور ميدانيًا (بصيغة yyyy-MM-dd). " +
                   "بعد تشغيل المحاكاة، ستظهر مقارنة مباشرة بالتاريخ الذي يتنبأ به المحرك لنفس الطور - " +
                   "أداة تحقق حقيقية لدقة الاحتياجات الحرارية (GDD) لكل طور.",
            AutoSize = true,
            MaximumSize = new Size(660, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 8, 0, 0)
        };

        var wrapper = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
        wrapper.Controls.Add(_phenologyGrid);
        wrapper.Controls.Add(buttonRow);
        wrapper.Controls.Add(helpLabel);
        return wrapper;
    }

    private NumericUpDown _climateDeltaTempNumeric = null!;
    private readonly CultivarDatabase _db = new();
    private Label _mineralizationHint = null!;
    private NumericUpDown _soilNOrgNumeric = null!;
    private SoilProfile _soilProfile = new() { SoilOrganicNPercent = 0.21, FractionMineralizableN = 0.10 };
    private NumericUpDown _soilFminNumeric = null!;
    private ComboBox _climateCo2Combo = null!;
    private DataGridView _climateGrid = null!;
    private Label _climateSummaryLabel = null!;

    private DataGridView _cultivarGrid = null!;

    private Control BuildCultivarLibrarySection()
    {
        var wrapper = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true };
        wrapper.Controls.Add(BuildSectionTitle("🌱 مكتبة الأصناف — احفظ معايرتك واسترجعها"));

        var hint = new Label
        {
            Text = "احفظ معاملات الصنف الحالي باسمه، ثم استرجعه لاحقاً بنقرة واحدة. الملف محفوظ بجانب البرنامج (gcsar_cultivars.db).",
            AutoSize = true, MaximumSize = new Size(660, 0),
            ForeColor = Theme.TextSecondary, Margin = new Padding(0, 0, 0, 10)
        };
        wrapper.Controls.Add(hint);

        // شريط الأزرار
        var btnRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, Margin = new Padding(0, 0, 0, 10) };

        var saveBtn = new Button { Text = "💾  احفظ الصنف الحالي", Width = 180, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Theme.Primary, ForeColor = Color.White, Cursor = Cursors.Hand };
        saveBtn.FlatAppearance.BorderSize = 0;
        saveBtn.Click += SaveCultivarButton_Click;

        var loadBtn = new Button { Text = "📂  حمّل الصنف المُحدَّد", Width = 180, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Theme.SurfaceLight, ForeColor = Theme.PrimaryDark, Cursor = Cursors.Hand, Margin = new Padding(8, 0, 0, 0) };
        loadBtn.FlatAppearance.BorderColor = Theme.BorderSoft;
        loadBtn.Click += LoadCultivarButton_Click;

        var deleteBtn = new Button { Text = "🗑️  حذف", Width = 100, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Theme.SurfaceLight, ForeColor = Color.Firebrick, Cursor = Cursors.Hand, Margin = new Padding(8, 0, 0, 0) };
        deleteBtn.FlatAppearance.BorderColor = Theme.BorderSoft;
        deleteBtn.Click += DeleteCultivarButton_Click;

        btnRow.Controls.AddRange(new Control[] { saveBtn, loadBtn, deleteBtn });
        wrapper.Controls.Add(btnRow);

        // جدول الأصناف
        _cultivarGrid = new DataGridView
        {
            Width = 660, Height = 240,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false, ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false, Margin = new Padding(0, 0, 0, 0)
        };
        _cultivarGrid.Columns.Add("Id",   "Id");     _cultivarGrid.Columns["Id"]!.Visible = false;
        _cultivarGrid.Columns.Add("Crop",      "المحصول");
        _cultivarGrid.Columns.Add("Cultivar",  "الصنف");
        _cultivarGrid.Columns.Add("Source",    "المصدر");
        _cultivarGrid.Columns.Add("Date",      "تاريخ المعايرة");
        _cultivarGrid.Columns.Add("Notes",     "ملاحظات");
        ApplyGridTheme(_cultivarGrid);
        wrapper.Controls.Add(_cultivarGrid);

        RefreshCultivarGrid();
        return wrapper;
    }

    private void RefreshCultivarGrid()
    {
        _cultivarGrid.Rows.Clear();
        foreach (var s in _db.GetAllCultivars())
            _cultivarGrid.Rows.Add(s.Id, s.CropName, s.CultivarName, s.Source, s.CalibrationDate, s.Notes);
    }

    private void SaveCultivarButton_Click(object? sender, EventArgs e)
    {
        var nameForm = new Form { Text = "احفظ الصنف", Width = 440, Height = 240, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 2, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var nameBox = new TextBox { Text = _workingCrop.CultivarName, Width = 240 };
        var sourceBox = new TextBox { Text = "معايرة ميدانية", Width = 240 };
        var notesBox = new TextBox { Width = 240, Multiline = true, Height = 50 };

        layout.Controls.Add(new Label { Text = "اسم الصنف:", AutoSize = true, Anchor = AnchorStyles.Right }, 0, 0);
        layout.Controls.Add(nameBox, 1, 0);
        layout.Controls.Add(new Label { Text = "المصدر:", AutoSize = true, Anchor = AnchorStyles.Right }, 0, 1);
        layout.Controls.Add(sourceBox, 1, 1);
        layout.Controls.Add(new Label { Text = "ملاحظات:", AutoSize = true, Anchor = AnchorStyles.Right }, 0, 2);
        layout.Controls.Add(notesBox, 1, 2);

        var okBtn = new Button { Text = "حفظ", DialogResult = DialogResult.OK, Dock = DockStyle.Right, Width = 80 };
        layout.Controls.Add(okBtn, 1, 3);
        nameForm.Controls.Add(layout);
        nameForm.AcceptButton = okBtn;

        if (nameForm.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            _db.SaveCultivar(new CultivarRecord(
                _workingCrop.CropName,
                nameBox.Text.Trim(),
                _workingCrop,
                sourceBox.Text.Trim(),
                DateTime.Today.ToString("yyyy-MM-dd"),
                notesBox.Text.Trim()));
            RefreshCultivarGrid();
            MessageBox.Show(this, $"تم حفظ الصنف «{nameBox.Text}» بنجاح.", "تم الحفظ", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"فشل الحفظ: {ex.Message}", "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void LoadCultivarButton_Click(object? sender, EventArgs e)
    {
        if (_cultivarGrid.SelectedRows.Count == 0) { MessageBox.Show(this, "اختر صنفاً من الجدول أولاً."); return; }
        long id = Convert.ToInt64(_cultivarGrid.SelectedRows[0].Cells["Id"].Value);
        var p = _db.LoadParameters(id);
        if (p is null) { MessageBox.Show(this, "فشل تحميل البيانات."); return; }
        _workingCrop = p;
        RefreshParameterSliders();
        MessageBox.Show(this, $"تم تحميل الصنف «{p.CultivarName}» — راجع تبويب معاملات المحصول.", "تم التحميل", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void DeleteCultivarButton_Click(object? sender, EventArgs e)
    {
        if (_cultivarGrid.SelectedRows.Count == 0) { MessageBox.Show(this, "اختر صنفاً للحذف."); return; }
        var name = _cultivarGrid.SelectedRows[0].Cells["Cultivar"].Value?.ToString();
        if (MessageBox.Show(this, $"حذف الصنف «{name}»؟", "تأكيد", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        long id = Convert.ToInt64(_cultivarGrid.SelectedRows[0].Cells["Id"].Value);
        _db.DeleteCultivar(id);
        RefreshCultivarGrid();
    }

    private void BuildCultivarLibrarySection_placeholder() { } // فاصل

    /// <summary>
    /// يُعيد بناء مجموعة أشرطة المعاملات بعد تحميل صنف من قاعدة البيانات —
    /// الأبسط والأكثر أماناً من محاولة تحديث كل شريط بشكل فردي.
    /// </summary>
    private void RefreshParameterSliders()
    {
        _parameterSet = new CropParameterSet(_workingCrop, _cropFamily);
        var names  = _parameterSet.ParameterNames;
        var values = _parameterSet.GetValues();
        var bounds = _parameterSet.GetBounds();

        for (int i = 0; i < names.Count; i++)
        {
            string name = names[i];
            double val  = values[i];
            double min  = bounds[i].Min;
            double max  = bounds[i].Max;

            foreach (var t in GetAllControls<TrackBar>()
                .Where(t => t.Tag?.ToString() == name))
            {
                t.Value = ScaleToTrackBar(val, min, max);
            }
        }
    }

    private Control BuildClimateScenarioSection()
    {
        var wrapper = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true };

        wrapper.Controls.Add(BuildSectionTitle("سيناريو تغيّر المناخ - أثر الحرارة وCO2 على الغلة والري"));

        var hint = new Label
        {
            Text = "يُقارن السيناريو الحالي (كما هو، بلا تغيير) بسيناريو مناخي مُعدَّل بإزاحة حرارة وتركيز CO2 - راجع CLIMATE_CHANGE_ROADMAP.md للأساس العلمي.",
            AutoSize = true,
            MaximumSize = new Size(660, 0),
            ForeColor = Theme.TextSecondary,
            Margin = new Padding(0, 0, 0, 14)
        };
        wrapper.Controls.Add(hint);

        var inputsRow = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
        inputsRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        inputsRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var tempLabel = new Label { Text = "إزاحة الحرارة (°م، عن المتوسط الحالي):", AutoSize = true, Margin = new Padding(0, 8, 10, 0) };
        _climateDeltaTempNumeric = new NumericUpDown
        {
            Minimum = -2, Maximum = 6, DecimalPlaces = 1, Increment = 0.5m, Value = 2.1m, Width = 90
        };

        var co2Label = new Label { Text = "زيادة تركيز CO2 (عن قاعدة 400ppm):", AutoSize = true, Margin = new Padding(20, 8, 10, 0) };
        _climateCo2Combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 100 };
        foreach (var pct in new[] { 0, 10, 20, 30, 50, 100 }) _climateCo2Combo.Items.Add($"+{pct}%");
        _climateCo2Combo.SelectedIndex = 0;

        inputsRow.Controls.Add(tempLabel, 0, 0);
        inputsRow.Controls.Add(_climateDeltaTempNumeric, 1, 0);
        var co2Panel = new FlowLayoutPanel { AutoSize = true };
        co2Panel.Controls.Add(co2Label);
        co2Panel.Controls.Add(_climateCo2Combo);
        inputsRow.Controls.Add(co2Panel, 0, 1);
        inputsRow.SetColumnSpan(co2Panel, 2);
        wrapper.Controls.Add(inputsRow);

        var runButton = new Button
        {
            Text = "🌍  شغّل السيناريو المناخي",
            Width = 660,
            Height = 40,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Primary,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 6, 0, 12)
        };
        runButton.FlatAppearance.BorderSize = 0;
        runButton.Click += ClimateScenarioButton_Click;
        wrapper.Controls.Add(runButton);

        _climateGrid = new DataGridView
        {
            Width = 660,
            Height = 120,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            ReadOnly = true,
            RightToLeft = RightToLeft.No,
            Margin = new Padding(0, 0, 0, 10)
        };
        _climateGrid.Columns.Add("Case", "الحالة");
        _climateGrid.Columns.Add("Age", "عمر المحصول (يوم)");
        _climateGrid.Columns.Add("Biomass", "الكتلة الحيوية (كغ/هـ)");
        _climateGrid.Columns.Add("Yield", "الغلة (كغ/هـ)");
        _climateGrid.Columns.Add("IrrigEvents", "عدد أحداث الري");
        _climateGrid.Columns.Add("WaterReq", "الاحتياج المائي (مم)");
        _climateGrid.Columns.Add("WP", "WP (كغ/م³)");
        ApplyGridTheme(_climateGrid);
        wrapper.Controls.Add(_climateGrid);

        _climateSummaryLabel = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(660, 0),
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = Theme.PrimaryDark
        };
        wrapper.Controls.Add(_climateSummaryLabel);

        return wrapper;
    }

    private void ClimateScenarioButton_Click(object? sender, EventArgs e)
    {
        try
        {
            var soil = new SoilProfile
            {
                Name = "مُدخَل من الواجهة",
                Layers = _soilLayers.ToList(),
                SoilOrganicNPercent = _soilProfile.SoilOrganicNPercent,
                FractionMineralizableN = _soilProfile.FractionMineralizableN
            };
            if (soil.Layers.Count == 0)
            {
                MessageBox.Show(this, "أضف طبقة تربة واحدة على الأقل أولاً.", "تنبيه");
                return;
            }

            var baselineWeather = _importedWeather ?? SampleData.BuildWeather();
            var management = _managementEvents.ToList();
            var site = new SiteLocation
            {
                Name = "مُدخَل من الواجهة",
                LatitudeDegrees = (double)_latitudeNumeric.Value,
                ElevationM = (double)_elevationNumeric.Value
            };
            var sowingDate = _sowingDatePicker.Value.Date;

            double deltaTemp = (double)_climateDeltaTempNumeric.Value;
            double co2Percent = double.Parse(_climateCo2Combo.SelectedItem!.ToString()!.TrimStart('+').TrimEnd('%'));

            Cursor = Cursors.WaitCursor;
            var engine = new SimulationEngine();

            // الأساس: بلا أي تغيير مناخي، بنفس المدخلات الحالية تمامًا
            var baselineResult = engine.RunSimulation(_workingCrop.Clone(), soil, baselineWeather, management, site, sowingDate,
                stopAtMaturityIfNoHarvestEvent: _stopAtMaturityCheck.Checked);

            // السيناريو المناخي: طقس مُزاح حراريًا + معاملات محصول مُعدَّلة بأثر CO2
            var scenarioWeather = ClimateScenarioGenerator.ApplyTemperatureShift(baselineWeather, deltaTemp);
            var scenarioCrop = ClimateScenarioGenerator.ApplyCo2Effect(_workingCrop, _cropFamily, co2Percent);
            var scenarioResult = engine.RunSimulation(scenarioCrop, soil, scenarioWeather, management, site, sowingDate,
                stopAtMaturityIfNoHarvestEvent: _stopAtMaturityCheck.Checked);
            Cursor = Cursors.Default;

            _climateGrid.Rows.Clear();
            void AddRow(string name, SimulationResult r)
            {
                int ageDays = r.DailyStates.Count;
                double waterReq = r.TotalActualEvapotranspirationMm;
                int irrigEvents = r.DailyStates.Count(d => d.IrrigationAppliedMm > 0.01);
                double wp = waterReq > 1e-6 ? r.FinalYieldKgHa / (waterReq * 10.0) : 0.0;
                _climateGrid.Rows.Add(name, ageDays, r.FinalBiomassKgHa.ToString("F0"), r.FinalYieldKgHa.ToString("F0"),
                    irrigEvents, waterReq.ToString("F0"), wp.ToString("F2"));
            }
            AddRow("الأساس (بلا تغيّر)", baselineResult);
            AddRow($"السيناريو المناخي (+{deltaTemp:F1}°م، CO2 +{co2Percent:F0}%)", scenarioResult);

            double yieldChangePct = baselineResult.FinalYieldKgHa > 1e-6
                ? (scenarioResult.FinalYieldKgHa - baselineResult.FinalYieldKgHa) / baselineResult.FinalYieldKgHa * 100.0 : 0.0;
            int ageChangeDays = scenarioResult.DailyStates.Count - baselineResult.DailyStates.Count;
            double waterChangePct = baselineResult.TotalActualEvapotranspirationMm > 1e-6
                ? (scenarioResult.TotalActualEvapotranspirationMm - baselineResult.TotalActualEvapotranspirationMm) / baselineResult.TotalActualEvapotranspirationMm * 100.0 : 0.0;

            _climateSummaryLabel.Text =
                $"📊 التغيّر: الغلة {yieldChangePct:+0.0;-0.0}٪  |  عمر الموسم {ageChangeDays:+0;-0} يوم  |  الاحتياج المائي {waterChangePct:+0.0;-0.0}٪";
        }
        catch (Exception ex)
        {
            Cursor = Cursors.Default;
            MessageBox.Show(this, $"خطأ: {ex.Message}", "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private Control BuildDashboardSection(TabPage inputsPage, TabPage simulationPage, TabPage outputsPage)
    {
        var wrapper = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Padding = new Padding(10, 20, 10, 10) };

        var title = new Label
        {
            Text = "أهلًا بك في GCSAR.CropModel",
            AutoSize = true,
            Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            ForeColor = Theme.PrimaryDark,
            Margin = new Padding(0, 0, 0, 6)
        };
        var subtitle = new Label
        {
            Text = "اختر من أين تبدأ - أو انتقل مباشرة بين المدخلات والمحاكاة والمخرجات عبر التبويبات أعلاه.",
            AutoSize = true,
            Font = Theme.BodyFont,
            ForeColor = Theme.TextSecondary,
            Margin = new Padding(0, 0, 0, 24)
        };
        wrapper.Controls.Add(title);
        wrapper.Controls.Add(subtitle);

        Button QuickButton(string text, string subtext, TabPage target)
        {
            var btn = new CardButton
            {
                Title = text,
                Subtitle = subtext,
                Width = 700,
                Height = 78,
                NormalBack = Theme.SurfaceLight,
                HoverBack = ColorTranslator.FromHtml("#E6F4EC"),
                EdgeColor = Theme.BorderSoft,
                TitleColor = Theme.PrimaryDark,
                SubtitleColor = Theme.TextSecondary,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 12)
            };
            btn.Click += (s, e) => _outerTabs.SelectedTab = target;
            return btn;
        }

        wrapper.Controls.Add(QuickButton("📥 ابدأ بالمدخلات", "الموقع، التربة، الطقس، الري والتسميد، معاملات المحصول", inputsPage));
        wrapper.Controls.Add(QuickButton("▶️ اضبط خيارات المحاكاة", "المقارنة بالسيناريو الأمثل، عتبة الري MAD", simulationPage));
        wrapper.Controls.Add(QuickButton("📊 اعرض المخرجات", "الرسوم البيانية ومقارنة السيناريوهات الأربعة", outputsPage));

        return wrapper;
    }

    private DataGridView _scenarioGrid = null!;
    private Chart _scenarioChart = null!;

    private Control BuildScenarioComparisonSection()
    {
        var wrapper = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true };

        wrapper.Controls.Add(BuildSectionTitle("مقارنة السيناريوهات الأربعة (فعلي / بلا إجهاد مائي / بلا إجهاد أزوتي / بلا إجهاد كليًا)"));

        var hint = new Label
        {
            Text = "يُشغِّل المحرك الحقيقي أربع مرات بنفس المدخلات الحالية، فقط بتبديل خياري الإجهاد - فكرة اقترحها الباحث.",
            AutoSize = true,
            MaximumSize = new Size(660, 0),
            ForeColor = Theme.TextSecondary,
            Margin = new Padding(0, 0, 0, 10)
        };
        wrapper.Controls.Add(hint);

        var runButton = new Button
        {
            Text = "🔬  تشغيل السيناريوهات الأربعة",
            Width = 660,
            Height = 40,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Primary,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 0, 12)
        };
        runButton.FlatAppearance.BorderSize = 0;
        runButton.Click += ScenarioComparisonButton_Click;
        wrapper.Controls.Add(runButton);

        _scenarioGrid = new DataGridView
        {
            Width = 660,
            Height = 150,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            ReadOnly = true,
            RightToLeft = RightToLeft.No,
            Margin = new Padding(0, 0, 0, 12)
        };
        _scenarioGrid.Columns.Add("Scenario", "السيناريو");
        _scenarioGrid.Columns.Add("Yield", "الغلة (كغ/هـ)");
        _scenarioGrid.Columns.Add("Biomass", "الكتلة الحيوية (كغ/هـ)");
        _scenarioGrid.Columns.Add("AutoN", "أزوت تلقائي مُضاف (كغ/هـ)");
        ApplyGridTheme(_scenarioGrid);
        _scenarioGrid.Columns[0].FillWeight = 260; // عمود الاسم أعرض كي لا تُقصّ أسماء السيناريوهات
        wrapper.Controls.Add(_scenarioGrid);

        _scenarioChart = new Chart { Width = 660, Height = 260, RightToLeft = RightToLeft.No };
        var area = new ChartArea("main");
        area.AxisY.Title = "الغلة — كغ/هـ";
        area.AxisY.MajorGrid.LineColor = Color.Gainsboro;
        area.AxisX.Interval = 1;
        area.AxisX.MajorGrid.Enabled = false;
        _scenarioChart.ChartAreas.Add(area);
        _scenarioChart.Titles.Add(new Title("مقارنة الغلة عبر السيناريوهات") { Font = new Font("Segoe UI", 11.5f, FontStyle.Bold) });
        var series = new Series("Yield") { ChartType = SeriesChartType.Column, Color = ColorTranslator.FromHtml("#2E7D5B") };
        _scenarioChart.Series.Add(series);
        wrapper.Controls.Add(_scenarioChart);

        return wrapper;
    }

    private void ScenarioComparisonButton_Click(object? sender, EventArgs e)
    {
        try
        {
            var soil = new SoilProfile
            {
                Name = "مُدخَل من الواجهة",
                Layers = _soilLayers.ToList(),
                SoilOrganicNPercent = _soilProfile.SoilOrganicNPercent,
                FractionMineralizableN = _soilProfile.FractionMineralizableN
            };
            if (soil.Layers.Count == 0)
            {
                MessageBox.Show(this, "أضف طبقة تربة واحدة على الأقل أولاً.", "تنبيه");
                return;
            }

            var weather = _importedWeather ?? SampleData.BuildWeather();
            var management = _managementEvents.ToList();
            var site = new SiteLocation
            {
                Name = "مُدخَل من الواجهة",
                LatitudeDegrees = (double)_latitudeNumeric.Value,
                ElevationM = (double)_elevationNumeric.Value
            };
            var sowingDate = _sowingDatePicker.Value.Date;

            Cursor = Cursors.WaitCursor;
            var engine = new SimulationEngine();

            // ⚠️ إصلاح تناقض حقيقي بين هذه الأداة والزر الرئيسي: كانت تستخدم هامش
            // أمان إضافي (٩٠٪ من العتبة) بدل العتبة بالضبط كالزر الرئيسي - بناءً
            // على اكتشاف الأمس (الري الأكثر تكرارًا يرفع التبخر التراكمي فعليًا)،
            // هذا الهامش الزائد كان يُسبِّب ريًّا أكثر تكرارًا من اللازم، فيُنتج
            // غلة "أمثل" أقل من الواقع دون سبب فيزيائي - فقط عدم اتساق تصميمي.
            // الآن: نفس منطق الزر الرئيسي بالضبط (العتبة الفسيولوجية مباشرة).
            var noWaterCrop = _workingCrop.Clone();
            noWaterCrop.AutoIrrigationTriggerFraction = Math.Min(noWaterCrop.AutoIrrigationTriggerFraction, noWaterCrop.AllowableDepletionFraction);
            var noStressCrop = _workingCrop.Clone();
            noStressCrop.AutoIrrigationTriggerFraction = Math.Min(noStressCrop.AutoIrrigationTriggerFraction, noStressCrop.AllowableDepletionFraction);

            // ✅ السيناريوهات الأربعة — التعريف الصحيح:
            // فعلي: جدول المستخدم كاملاً
            // بلا إجهاد مائي: ري تلقائي + تسميد المستخدم (يقيس أثر الري وحده)
            // بلا إجهاد أزوتي: ري المستخدم + N تلقائي (يقيس أثر N وحده)
            // بلا إجهاد كليًا: قائمة فارغة + ري وN تلقائيان = الإمكانية الكامنة الحقيقية
            var noIrrigMgmt = management
                .Where(m => m.Type != ManagementEventType.Irrigation).ToList();
            var emptyMgmt = new List<ManagementEvent>();

            var baseR = engine.RunSimulation(_workingCrop.Clone(), soil, weather, management, site, sowingDate, false, false);
            var noWaterR = engine.RunSimulation(noWaterCrop, soil, weather, noIrrigMgmt, site, sowingDate, true, false);
            var noNR = engine.RunSimulation(_workingCrop.Clone(), soil, weather, management, site, sowingDate, false, true);
            var noStressR = engine.RunSimulation(noStressCrop, soil, weather, emptyMgmt, site, sowingDate, true, true);
            Cursor = Cursors.Default;

            _scenarioGrid.Rows.Clear();
            void AddRow(string name, SimulationResult r) => _scenarioGrid.Rows.Add(
                name, r.FinalYieldKgHa.ToString("F0"), r.FinalBiomassKgHa.ToString("F0"), r.TotalAutoAppliedNitrogenKgHa.ToString("F0"));

            AddRow("فعلي (الجدول الحالي)", baseR);
            AddRow("بلا إجهاد مائي", noWaterR);
            AddRow("بلا إجهاد أزوتي", noNR);
            AddRow("بلا إجهاد كليًا (الإمكانية الكامنة)", noStressR);

            var series = _scenarioChart.Series["Yield"];
            series.Points.Clear();
            // AddXY بنص كقيمة X يضع كل الأعمدة عند X=0 فتتراكب فوق بعضها (خلل عرض)؛
            // الصحيح: AddY (فهرس متسلسل) + AxisLabel للتسمية
            // قيمة X رقمية صريحة (1..4): AddY/AddXY بنص كانا يضعان الأعمدة كلها عند الموضع نفسه
            int barIndex = 0;
            void AddBar(string label, double yield, string colorHex)
            {
                barIndex++;
                int i = series.Points.AddXY(barIndex, yield);
                series.Points[i].AxisLabel = label;
                series.Points[i].Color = ColorTranslator.FromHtml(colorHex);
                series.Points[i].Label = yield.ToString("F0");
            }
            AddBar("فعلي", baseR.FinalYieldKgHa, "#0E6BA8");
            AddBar("بلا ماء", noWaterR.FinalYieldKgHa, "#14B8A6");
            AddBar("بلا أزوت", noNR.FinalYieldKgHa, "#F59E0B");
            AddBar("بلا إجهاد", noStressR.FinalYieldKgHa, "#2E7D5B");
        }
        catch (Exception ex)
        {
            Cursor = Cursors.Default;
            MessageBox.Show(this, $"خطأ: {ex.Message}", "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private Control BuildChartsSection()
    {
        var wrapper = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };

        _chartsPlaceholder = new Label
        {
            Text = "شغّل المحاكاة أولاً من أي تبويب - سترتسم الرسوم هنا تلقائيًا بعدها.",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 0, 0, 10)
        };
        wrapper.Controls.Add(_chartsPlaceholder);

        _laiChart = BuildSingleSeriesChart("مؤشر المساحة الورقية (LAI)", "#2a78d6");
        _biomassChart = BuildSingleSeriesChart("الكتلة الحيوية (كغ/هـ)", "#1baf7a");
        _stressChart = BuildStressChart();
        _waterBalanceChart = BuildWaterBalanceChart();
        _weatherChart = BuildWeatherChart();

        wrapper.Controls.Add(_laiChart);
        wrapper.Controls.Add(_biomassChart);
        wrapper.Controls.Add(_stressChart);
        wrapper.Controls.Add(_waterBalanceChart);

        var weatherToggles = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
        _showTempCheck = new CheckBox { Text = "🌡️ إظهار خطوط الحرارة", Checked = true, AutoSize = true, Margin = new Padding(0, 0, 16, 0) };
        _showEt0Check = new CheckBox { Text = "💧 إظهار ET0", Checked = true, AutoSize = true };
        _showTempCheck.CheckedChanged += (s, e) => UpdateWeatherChartVisibility();
        _showEt0Check.CheckedChanged += (s, e) => UpdateWeatherChartVisibility();
        weatherToggles.Controls.Add(_showTempCheck);
        weatherToggles.Controls.Add(_showEt0Check);
        wrapper.Controls.Add(weatherToggles);
        wrapper.Controls.Add(_weatherChart);
        return wrapper;
    }

    private void UpdateWeatherChartVisibility()
    {
        string[] tempSeries = { "MaxTemp", "MinTemp", "Tbase", "ToptLow", "ToptHigh", "TmaxThreshold" };
        foreach (var name in tempSeries)
            if (_weatherChart.Series.IndexOf(name) >= 0)
                _weatherChart.Series[name].Enabled = _showTempCheck.Checked;

        if (_weatherChart.Series.IndexOf("ET0") >= 0)
            _weatherChart.Series["ET0"].Enabled = _showEt0Check.Checked;
    }

    private static Chart BuildWeatherChart()
    {
        var chart = new Chart { Width = 660, Height = 280, Margin = new Padding(0, 0, 0, 10), RightToLeft = RightToLeft.No };
        var area = new ChartArea("main");
        area.AxisX.LabelStyle.Format = "MM-dd";
        area.AxisX.IntervalType = DateTimeIntervalType.Days;
        area.AxisX.MajorGrid.LineColor = Color.Gainsboro;

        // محور رأسي أول (يسار): درجة الحرارة °م
        area.AxisY.Title = "درجة الحرارة — °م";
        area.AxisY.MajorGrid.LineColor = Color.Gainsboro;

        // محور رأسي ثانٍ (يمين): التبخر-نتح المرجعي مم - مفعَّل صراحة كمحور مستقل
        area.AxisY2.Enabled = AxisEnabled.True;
        area.AxisY2.Title = "ET0 المرجعي — مم/يوم";
        area.AxisY2.MajorGrid.Enabled = false; // خطوط شبكة المحور الثانوي مُعطَّلة عمدًا لتفادي تشويش الرسم بشبكتين متداخلتين

        chart.ChartAreas.Add(area);
        chart.Titles.Add(new Title("بيانات الطقس: الحرارة والتبخر-نتح المرجعي") { Font = new Font("Segoe UI", 11.5f, FontStyle.Bold) });

        chart.Series.Add(new Series("MaxTemp") { ChartType = SeriesChartType.Line, XValueType = ChartValueType.Date, BorderWidth = 2, Color = ColorTranslator.FromHtml("#c0392b") });
        chart.Series.Add(new Series("MinTemp") { ChartType = SeriesChartType.Line, XValueType = ChartValueType.Date, BorderWidth = 2, Color = ColorTranslator.FromHtml("#2a78d6") });
        chart.Series.Add(new Series("ET0") { ChartType = SeriesChartType.Line, XValueType = ChartValueType.Date, BorderWidth = 2, Color = ColorTranslator.FromHtml("#1baf7a"), YAxisType = AxisType.Secondary });

        // خطوط الحرارة الكاردينالية الأفقية الثابتة (على المحور الأول - درجات الحرارة)
        (string Name, string ColorHex)[] cardinalLines =
        {
            ("Tbase", "#7f8c8d"), ("ToptLow", "#e67e22"), ("ToptHigh", "#e67e22"), ("TmaxThreshold", "#8e44ad")
        };
        foreach (var (name, colorHex) in cardinalLines)
        {
            chart.Series.Add(new Series(name)
            {
                ChartType = SeriesChartType.Line, XValueType = ChartValueType.Date,
                BorderWidth = 2, BorderDashStyle = ChartDashStyle.Dash,
                Color = ColorTranslator.FromHtml(colorHex)
            });
        }

        var legend = new Legend("main") { Docking = Docking.Bottom };
        chart.Legends.Add(legend);
        foreach (Series s in chart.Series) s.Legend = "main";

        return chart;
    }

    private static Chart BuildWaterBalanceChart()
    {
        var chart = new Chart { Width = 660, Height = 260, Margin = new Padding(0, 0, 0, 10), RightToLeft = RightToLeft.No };
        var area = new ChartArea("main");
        area.AxisX.LabelStyle.Format = "MM-dd";
        area.AxisX.IntervalType = DateTimeIntervalType.Days;
        area.AxisX.MajorGrid.LineColor = Color.Gainsboro;
        area.AxisY.MajorGrid.LineColor = Color.Gainsboro;
        area.AxisY.Title = "رطوبة التربة — مم";
        chart.ChartAreas.Add(area);
        chart.Titles.Add(new Title("الميزان الرطوبي - الحالة الفعلية") { Font = new Font("Segoe UI", 11.5f, FontStyle.Bold) });

        // منحنى الرطوبة الفعلية - خط متصل سميك (محور الاهتمام)
        chart.Series.Add(new Series("Moisture")
        {
            ChartType = SeriesChartType.Line, XValueType = ChartValueType.Date,
            BorderWidth = 3, Color = ColorTranslator.FromHtml("#2a78d6")
        });

        // أربعة خطوط مرجعية أفقية ثابتة - منقّطة عمدًا (خلفية داعمة، لا تنافس منحنى البيانات)
        (string Name, string ColorHex)[] refLines =
        {
            ("Saturation", "#000000"), ("FieldCapacity", "#2a78d6"),
            ("WiltingPoint", "#c0392b"), ("MAD", "#1baf7a")
        };
        foreach (var (name, colorHex) in refLines)
        {
            chart.Series.Add(new Series(name)
            {
                ChartType = SeriesChartType.Line, XValueType = ChartValueType.Date,
                BorderWidth = 2, BorderDashStyle = ChartDashStyle.Dash,
                Color = ColorTranslator.FromHtml(colorHex)
            });
        }

        var legend = new Legend("main") { Docking = Docking.Bottom };
        chart.Legends.Add(legend);
        foreach (Series s in chart.Series) s.Legend = "main";

        return chart;
    }

    private static Chart BuildSingleSeriesChart(string title, string colorHex)
    {
        var chart = new Chart { Width = 660, Height = 220, Margin = new Padding(0, 0, 0, 10), RightToLeft = RightToLeft.No };
        var area = new ChartArea("main");
        area.AxisX.LabelStyle.Format = "MM-dd";
        area.AxisX.IntervalType = DateTimeIntervalType.Days;
        area.AxisX.MajorGrid.LineColor = Color.Gainsboro;
        area.AxisY.MajorGrid.LineColor = Color.Gainsboro;
        chart.ChartAreas.Add(area);

        var titleObj = new Title(title) { Font = new Font("Segoe UI", 11.5f, FontStyle.Bold) };
        chart.Titles.Add(titleObj);

        var series = new Series("s1")
        {
            ChartType = SeriesChartType.Line,
            XValueType = ChartValueType.Date,
            BorderWidth = 2,
            Color = ColorTranslator.FromHtml(colorHex)
        };
        chart.Series.Add(series);
        return chart;
    }

    private static Chart BuildStressChart()
    {
        var chart = new Chart { Width = 660, Height = 240, Margin = new Padding(0, 0, 0, 10), RightToLeft = RightToLeft.No };
        var area = new ChartArea("main");
        area.AxisX.LabelStyle.Format = "MM-dd";
        area.AxisX.IntervalType = DateTimeIntervalType.Days;
        area.AxisY.Minimum = 0;
        area.AxisY.Maximum = 1;
        area.AxisX.MajorGrid.LineColor = Color.Gainsboro;
        area.AxisY.MajorGrid.LineColor = Color.Gainsboro;
        chart.ChartAreas.Add(area);
        chart.Titles.Add(new Title("عوامل الإجهاد (1.00 = بدون إجهاد)") { Font = new Font("Segoe UI", 11.5f, FontStyle.Bold) });

        chart.Series.Add(new Series("SWDF") { ChartType = SeriesChartType.Line, XValueType = ChartValueType.Date, BorderWidth = 2, Color = ColorTranslator.FromHtml("#2a78d6") });
        chart.Series.Add(new Series("NDF") { ChartType = SeriesChartType.Line, XValueType = ChartValueType.Date, BorderWidth = 2, Color = ColorTranslator.FromHtml("#8e44ad") });
        chart.Series.Add(new Series("Thermal") { ChartType = SeriesChartType.Line, XValueType = ChartValueType.Date, BorderWidth = 2, Color = ColorTranslator.FromHtml("#c0392b") });

        var legend = new Legend("main") { Docking = Docking.Bottom };
        chart.Legends.Add(legend);
        foreach (Series s in chart.Series) s.Legend = "main";

        return chart;
    }

    /// <summary>تُستدعى بعد كل تشغيلة ناجحة لتحديث الرسوم من DailyStates</summary>
    private void UpdateCharts(SimulationResult result)
    {
        if (result.DailyStates.Count == 0) return;

        _chartsPlaceholder.Visible = false;

        _laiChart.Series[0].Points.Clear();
        _biomassChart.Series[0].Points.Clear();
        foreach (Series s in _stressChart.Series) s.Points.Clear();
        foreach (Series s in _waterBalanceChart.Series) s.Points.Clear();
        foreach (Series s in _weatherChart.Series) s.Points.Clear();

        foreach (var d in result.DailyStates)
        {
            double x = d.Date.ToOADate();
            _laiChart.Series[0].Points.AddXY(x, d.LeafAreaIndex);
            _biomassChart.Series[0].Points.AddXY(x, d.AbovegroundBiomassKgHa);
            _stressChart.Series["SWDF"].Points.AddXY(x, d.WaterStressFactor);
            _stressChart.Series["NDF"].Points.AddXY(x, d.NitrogenStressFactor);
            _stressChart.Series["Thermal"].Points.AddXY(x, d.ThermalStressFactor);
            _waterBalanceChart.Series["Moisture"].Points.AddXY(x, d.SoilWaterContentMm);
            _weatherChart.Series["MaxTemp"].Points.AddXY(x, d.MaxTempC);
            _weatherChart.Series["MinTemp"].Points.AddXY(x, d.MinTempC);
            _weatherChart.Series["ET0"].Points.AddXY(x, d.ReferenceET0Mm);
        }

        // خطوط الحرارة الكاردينالية الأفقية الثابتة - من معاملات المحصول الحالية
        if (result.DailyStates.Count > 0)
        {
            double xStart = result.DailyStates[0].Date.ToOADate();
            double xEnd = result.DailyStates[^1].Date.ToOADate();
            void AddCardinalLine(string name, double value)
            {
                _weatherChart.Series[name].Points.AddXY(xStart, value);
                _weatherChart.Series[name].Points.AddXY(xEnd, value);
            }
            AddCardinalLine("Tbase", _workingCrop.BaseTemperatureC);
            AddCardinalLine("ToptLow", _workingCrop.OptimalTempLowC);
            AddCardinalLine("ToptHigh", _workingCrop.OptimalTempHighC);
            AddCardinalLine("TmaxThreshold", _workingCrop.MaxTempThresholdC);
        }

        // الخطوط المرجعية الأربعة الثابتة - مجموع كل الطبقات، لتكون على نفس مقياس
        // منحنى الرطوبة (SoilWaterContentMm هو مجموع الطبقات أيضًا). ⚠️ MAD المعروضة
        // هنا هي العتبة الإدارية (AutoIrrigationTriggerFraction) - قرار مبدئي غير
        // مؤكَّد من الباحث بعد؛ يمكن التبديل لاحقًا للعتبة الفسيولوجية أو كلتيهما.
        if (_lastSoilForCharts != null && _lastSoilForCharts.Layers.Count > 0 && result.DailyStates.Count > 0)
        {
            double satMm = 0, fcMm = 0, wpMm = 0;
            foreach (var layer in _lastSoilForCharts.Layers)
            {
                double porosity = Math.Max(layer.FieldCapacity, 1.0 - layer.BulkDensityGCm3 / 2.65);
                satMm += porosity * layer.ThicknessCm * 10.0;
                fcMm += layer.FieldCapacity * layer.ThicknessCm * 10.0;
                wpMm += layer.WiltingPoint * layer.ThicknessCm * 10.0;
            }
            double madMm = fcMm - _workingCrop.AutoIrrigationTriggerFraction * (fcMm - wpMm);

            double xStart = result.DailyStates[0].Date.ToOADate();
            double xEnd = result.DailyStates[^1].Date.ToOADate();

            void AddRefLine(string name, double yValue)
            {
                _waterBalanceChart.Series[name].Points.AddXY(xStart, yValue);
                _waterBalanceChart.Series[name].Points.AddXY(xEnd, yValue);
            }
            AddRefLine("Saturation", satMm);
            AddRefLine("FieldCapacity", fcMm);
            AddRefLine("WiltingPoint", wpMm);
            AddRefLine("MAD", madMm);
        }

        // علامة توصية تسميد تلقائية - أول يوم يبدأ فيه NDF بالانخفاض عن 1.00،
        // بملاحظة الباحث المباشرة على الرسم (لا حساب جديد، قراءة نقطة الانحراف
        // الأولى من نفس البيانات الموجودة أصلًا)
        _stressChart.ChartAreas[0].AxisX.StripLines.Clear();
        var firstStressDate = FindFirstNitrogenStressDate(result);
        if (firstStressDate.HasValue)
        {
            _stressChart.ChartAreas[0].AxisX.StripLines.Add(new StripLine
            {
                IntervalOffset = firstStressDate.Value.ToOADate(),
                StripWidth = 0.6,
                BackColor = ColorTranslator.FromHtml("#8e44ad"),
                Text = "توصية تسميد",
                Font = new Font("Segoe UI", 8f),
                ForeColor = ColorTranslator.FromHtml("#8e44ad")
            });
        }
    }

    /// <summary>أول يوم يبدأ فيه إجهاد أزوتي حقيقي (NDF<1.00) - يمثّل أقرب تاريخ تحتاج فيه دفعة تسميد جديدة</summary>
    private static DateTime? FindFirstNitrogenStressDate(SimulationResult result) =>
        result.DailyStates.FirstOrDefault(d => d.NitrogenStressFactor < 0.995)?.Date;

    private Control BuildManagementSection()
    {
        _managementGrid = new DataGridView
        {
            DataSource = _managementEvents,
            AutoGenerateColumns = false, // يدويًا هذه المرة - عمود النوع يحتاج قائمة منسدلة لا نصًا حرًا
            Width = 660,
            Height = 180,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            RightToLeft = RightToLeft.No
        };

        _managementGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(ManagementEvent.Date),
            HeaderText = "التاريخ",
            DefaultCellStyle = new DataGridViewCellStyle { Format = "yyyy-MM-dd" }
        });

        var typeColumn = new DataGridViewComboBoxColumn
        {
            DataPropertyName = nameof(ManagementEvent.Type),
            HeaderText = "النوع",
            DataSource = Enum.GetValues(typeof(ManagementEventType))
        };
        _managementGrid.Columns.Add(typeColumn);

        _managementGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(ManagementEvent.AmountMm),
            HeaderText = "كمية الري (مم)"
        });
        _managementGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            DataPropertyName = nameof(ManagementEvent.AmountKgNHa),
            HeaderText = "كمية الأزوت (كغ/هـ)"
        });

        ApplyGridTheme(_managementGrid);

        var addIrrigationButton = SmallActionButton("💧 + ري");
        addIrrigationButton.Click += (s, e) =>
        {
            var lastDate = _managementEvents.Count > 0
                ? _managementEvents.Max(m => m.Date)
                : _sowingDatePicker.Value;
            _managementEvents.Add(new ManagementEvent
            {
                Date = lastDate.AddDays(7),
                Type = ManagementEventType.Irrigation,
                AmountMm = 30
            });
        };

        var addFertilizationButton = SmallActionButton("🌿 + تسميد");
        addFertilizationButton.Click += (s, e) =>
        {
            var lastDate = _managementEvents.Count > 0
                ? _managementEvents.Max(m => m.Date)
                : _sowingDatePicker.Value;
            _managementEvents.Add(new ManagementEvent
            {
                Date = lastDate.AddDays(7),
                Type = ManagementEventType.Fertilization,
                AmountKgNHa = 30
            });
        };

        // الحصاد حدث ملزم ينهي المحاكاة: حدث واحد فقط؛ الزر يستبدل أي حدث حصاد سابق.
        // التاريخ الافتراضي مقترح (بعد آخر حدث بأسبوعين) ويُعدَّل مباشرة داخل الخلية.
        var addHarvestButton = SmallActionButton("🌾 + حصاد");
        addHarvestButton.Click += (s, e) =>
        {
            var previous = _managementEvents.Where(m => m.Type == ManagementEventType.Harvest).ToList();
            foreach (var p in previous) _managementEvents.Remove(p);
            var lastDate = _managementEvents.Count > 0
                ? _managementEvents.Max(m => m.Date)
                : _sowingDatePicker.Value;
            _managementEvents.Add(new ManagementEvent
            {
                Date = lastDate.AddDays(14),
                Type = ManagementEventType.Harvest
            });
        };

        var removeButton = SmallActionButton("🗑 حذف الحدث الأخير");
        removeButton.Click += (s, e) =>
        {
            if (_managementEvents.Count > 0) _managementEvents.RemoveAt(_managementEvents.Count - 1);
        };

        var buttonRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true };
        buttonRow.Controls.Add(addIrrigationButton);
        buttonRow.Controls.Add(addFertilizationButton);
        buttonRow.Controls.Add(addHarvestButton);
        buttonRow.Controls.Add(removeButton);

        var helpLabel = new Label
        {
            Text = "عدّل التاريخ مباشرة داخل الخلية بصيغة yyyy-MM-dd. الري يستخدم عمود (مم) فقط، والتسميد عمود (كغ/هـ) فقط. الحصاد حدث ملزم: إن لم تُضِف حدث حصاد ينتهي النموذج عند الجهوزية للحصاد؛ والحصاد قبل النضج تُخفَّض غلته بنسبة امتلاء الحبوب (صفر قبل الإزهار).",
            AutoSize = true,
            MaximumSize = new Size(660, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 4, 0, 0)
        };

        var wrapper = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
        wrapper.Controls.Add(_managementGrid);
        wrapper.Controls.Add(buttonRow);
        wrapper.Controls.Add(helpLabel);
        return wrapper;
    }

    private Control BuildWeatherSection()
    {
        var importButton = SmallActionButton("📂 استيراد طقس من ملف CSV...");
        _weatherStatusLabel = new Label
        {
            Text = "لم يُستورَد ملف - سيُستخدم طقس توضيحي افتراضي (SampleData) عند التشغيل.",
            AutoSize = true,
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 6, 0, 0)
        };

        importButton.Click += (s, e) =>
        {
            using var dialog = new OpenFileDialog { Filter = "ملفات CSV|*.csv", Title = "اختر ملف طقس CSV" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                _importedWeather = WeatherCsvImporter.Import(dialog.FileName);
                // المدى الزمني يُعرَض عمدًا: أسرع طريقة ليكتشف الباحث بنفسه خطأ صيغة التاريخ
                var firstDay = _importedWeather[0].Date;
                var lastDay = _importedWeather[_importedWeather.Count - 1].Date;
                _weatherStatusLabel.Text = $"تم تحميل {_importedWeather.Count} يوم ({firstDay:yyyy-MM-dd} إلى {lastDay:yyyy-MM-dd}) من: {Path.GetFileName(dialog.FileName)}";
                _weatherStatusLabel.ForeColor = SystemColors.ControlText;
                if (WeatherCsvImporter.LastWarnings.Count > 0)
                {
                    _weatherStatusLabel.Text += " ⚠ " + string.Join(" | ", WeatherCsvImporter.LastWarnings);
                    _weatherStatusLabel.ForeColor = Color.DarkOrange;
                }
            }
            catch (Exception ex)
            {
                _importedWeather = null;
                _weatherStatusLabel.Text = $"فشل الاستيراد: {ex.Message}";
                _weatherStatusLabel.ForeColor = Color.DarkRed;
            }
        };

        var helpLabel = new Label
        {
            Text = "الصيغة المطلوبة: عناوين أعمدة Date, MaxTempC, MinTempC, SolarRadiationMJ إلزامية، " +
                   "وPrecipitationMm, VPD_kPa, WindSpeedMs اختيارية.",
            AutoSize = true,
            MaximumSize = new Size(660, 0),
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(0, 4, 0, 0)
        };

        var wrapper = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
        wrapper.Controls.Add(importButton);
        wrapper.Controls.Add(_weatherStatusLabel);
        wrapper.Controls.Add(helpLabel);
        return wrapper;
    }

    private Control BuildParameterRow(int index, string name)
    {
        double min = _bounds[index].Min;
        double max = _bounds[index].Max;
        double current = _currentValues[index];

        var row = new TableLayoutPanel
        {
            ColumnCount = 5,
            RowCount = 1,
            AutoSize = true,
            Width = 740,
            Margin = new Padding(0, 0, 0, 10)
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 65));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 32));

        var nameLabel = new Label
        {
            Text = name,
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleRight
        };

        // الحرارة الكاردينالية لا تحتاج دقة ثلاث خانات عشرية (اقتراح الباحث) - خانة واحدة تكفي
        string valueFormat = name is "ToptLow" or "ToptHigh" or "TmaxThreshold" or "MaxRootDepth" ? "0.0"
            : name.StartsWith("GDD_") ? "0"
            : "0.###";

        var boundsLabel = new Label
        {
            Text = $"({min:0.###} - {max:0.###})",
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleRight,
            RightToLeft = RightToLeft.No,
            ForeColor = SystemColors.GrayText
        };

        var track = new TrackBar
        {
            Minimum = 0,
            Maximum = 1000,
            TickStyle = TickStyle.None,
            Width = 340,
            Value = ScaleToTrackBar(current, min, max)
        };
        // ⚠️ إصلاح خلل حقيقي لاحظه الباحث: عجلة الفأرة تُغيِّر قيمة الشريط بالخطأ
        // لمجرد مرور المؤشر فوقه أثناء تمرير الصفحة (سلوك WinForms افتراضي غير
        // مرغوب) - يُعطَّل صراحة، لا تغيير إلا بسحب صريح أو أسهم لوحة المفاتيح
        // بعد النقر المتعمَّد على الشريط.
        track.MouseWheel += (s, e) => ((HandledMouseEventArgs)e).Handled = true;

        var valueLabel = new Label
        {
            Text = current.ToString(valueFormat),
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleLeft
        };

        track.ValueChanged += (s, e) =>
        {
            double actual = min + (track.Value / 1000.0) * (max - min);
            _currentValues[index] = actual;
            valueLabel.Text = actual.ToString(valueFormat);
            _parameterSet.SetValues(_currentValues);
        };

        var infoButton = new Button
        {
            Text = "؟",
            Width = 30,
            Height = 30,
            Margin = new Padding(2, 0, 0, 0),
            RightToLeft = RightToLeft.No,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Accent,
            ForeColor = Theme.TextPrimary,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        infoButton.FlatAppearance.BorderSize = 0;
        infoButton.Click += (s, e) => ShowParameterInfo(name);

        row.Controls.Add(nameLabel, 0, 0);
        row.Controls.Add(boundsLabel, 1, 0);
        row.Controls.Add(track, 2, 0);
        row.Controls.Add(valueLabel, 3, 0);
        row.Controls.Add(infoButton, 4, 0);
        return row;
    }

    /// <summary>
    /// قاموس مرجعي يشرح كل بارامتر: الاسم العلمي العالمي، المعنى، الوحدة، والمصدر -
    /// يُعرَض عند الضغط على زر "؟" بجانب كل شريط في تبويب معاملات المحصول.
    /// </summary>
    private static readonly Dictionary<string, (string FullName, string Meaning, string Unit, string Source, string YieldPathway, string CalibrationOrder)> ParameterInfo = new()
    {
        ["RUE"] = ("Radiation Use Efficiency - كفاءة استخدام الإشعاع",
            "كمية الكتلة الحيوية المُنتَجة لكل وحدة إشعاع ضوئي معترَض من الغطاء النباتي (معادلة مونتيث).",
            "غ كتلة حيوية / ميغاجول إشعاع معترَض",
            "Sinclair & Muchow (1999), Advances in Agronomy 65",
            "مسار الإشعاع مباشرة: كل غرام إشعاع معترَض يُنتج كتلة حيوية أكثر كلما ارتفع RUE → كتلة حيوية نهائية أعلى → غلة أعلى (بثبات دليل الحصاد). لا يُغيّر توقيت النمو، فقط سرعته وسقفه.",
            "المرحلة ٤ (كفاءة النمو) - على معاملة بلا إجهاد، بعد ضبط الأطوار (المرحلة ١) وثبات الغطاء الورقي (SLA/SeedlingBiomass/k_ext)، قبل دليل الحصاد"),
        ["WUE_star"] = ("Normalized Transpiration Use Efficiency (Tanner-Sinclair k) - كفاءة استخدام النتح المُطبَّعة",
            "كتلة حيوية منتَجة لكل مم نتح، منسوبة إلى عجز ضغط بخار الماء (VPD) لإزالة أثر جفاف الهواء اليومي.",
            "كغ/هـ لكل مم نتح لكل kPa VPD",
            "Tanner & Sinclair (1983)",
            "مسار موازٍ لـRUE عبر النتح بدل الإشعاع (ΔBp=min(ΔBr,ΔBt)) - يحكم النمو حين يكون الماء، لا الإشعاع، هو العامل الأكثر تقييدًا.",
            "المرحلة ٤ (كفاءة النمو) - على معاملة بلا إجهاد، بالتوازي مع RUE، بعد ثبات الغطاء الورقي"),
        ["Ncrit_slope"] = ("Critical N Dilution Curve Slope - ميل منحنى تركيز الأزوت الحرج",
            "معامل الانحدار في معادلة Justes (Nc% = a × biomass^-b) - يحدد سرعة انخفاض التركيز الحرج للأزوت مع زيادة الكتلة الحيوية.",
            "بلا وحدة (أُس)",
            "Justes et al. (1994)",
            "لا يُغيّر الكتلة الحيوية القصوى الممكنة، بل يحدد متى يبدأ الإجهاد الأزوتي (NDF) بالظهور فعليًا عند مستوى تسميد معطى - يؤثر على الغلة بشكل غير مباشر عبر توقيت الإجهاد لا حجمه.",
            "المرحلة ٥ (استجابة الإجهاد) - تحتاج معاملات مجهَدة، بعد استقرار مسارَي RUE/WUE*"),
        ["k_ext"] = ("Light Extinction Coefficient - معامل الإخماد الضوئي",
            "يحدد كفاءة اعتراض الغطاء النباتي للإشعاع بدلالة LAI، وفق قانون بير-لامبرت (fIPAR = 1 - e^(-k×LAI)).",
            "بلا وحدة",
            "Monsi & Saeki (1953)؛ تطبيق زراعي: Sinclair & Muchow (1999)",
            "يحدد كفاءة تحويل LAI الموجود فعليًا إلى اعتراض إشعاع حقيقي - قيمة أعلى تعني غطاءً أصغر يعترض إشعاعًا أكبر، فيُسرِّع بداية تراكم الكتلة الحيوية مبكرًا في الموسم.",
            "المرحلة ٣ (ميكانيكا اعتراض الضوء) - على معاملة بلا إجهاد، بعد ثبات نقطة انطلاق الغطاء الورقي، قبل RUE"),
        ["SLA"] = ("Specific Leaf Area - المساحة الورقية النوعية",
            "مساحة الورقة لكل وحدة كتلة جافة - تحدد مساحة الورقة الابتدائية عند الإنبات من كتلة احتياطي البذرة.",
            "م² لكل كغ كتلة جافة",
            "قيمة قياسية شائعة في نمذجة المحاصيل",
            "يؤثر فقط على *سرعة بدء* اعتراض الإشعاع في الأسابيع الأولى (نقطة انطلاق منحنى LAI اللوجستي) - لا على السقف النهائي لـLAI أو الكتلة الحيوية القصوى.",
            "المرحلة ٢ (تأسيس الغطاء الورقي) - بعد ضبط الأطوار (المرحلة ١)، على معاملة بلا إجهاد، مع SeedlingBiomass معًا"),
        ["SeedlingBiomass"] = ("Seedling Reserve Biomass - كتلة احتياطي البذرة",
            "كتلة احتياطي البذرة المُعبَّأة عند الإنبات - تُستخدَم مع SLA لاشتقاق مساحة الورقة الابتدائية.",
            "كغ/هـ",
            "تقدير حسب وزن البذرة وكثافة الزراعة",
            "نفس مسار SLA بالضبط - نقطة الانطلاق الفعلية لتوسّع الغطاء الورقي؛ خطأ هنا يتضخّم عبر كل مراحل النمو اللاحقة لأنه يُحدِّد اليوم الذي يبدأ فيه اعتراض الإشعاع فعليًا.",
            "المرحلة ٢ (تأسيس الغطاء الورقي) - بعد ضبط الأطوار (المرحلة ١)، على معاملة بلا إجهاد، مع SLA معًا"),
        ["ToptLow"] = ("Optimal Temperature (Lower Bound) - الحد الأدنى للنطاق الحراري الأمثل",
            "أدنى درجة حرارة يبدأ عندها النمو بالعمل بكامل كفاءته (بلا إجهاد حراري).",
            "°م",
            "منحلل الباحث الخاص (GCSARcrops) - قيم عامة غير معايرة لـ Ghota 82 بعد",
            "يضرب الناتج النهائي (كل المسارات معًا) كعامل إجهاد مضاعِف (Ks_حراري×SWDF×NDF) - يؤثر على كل الأطوار دفعة واحدة، لا مسارًا واحدًا محدَّدًا كبقية المعاملات.",
            "خارج ترتيب توليف الصنف الروتيني عمدًا - خاصية بيئية-فيزيولوجية شبه ثابتة (جنس/نوع)، لا بصمة صنف؛ عدّلها فقط لضبط سلوك مناخي عام، لا لتمييز صنف عن آخر"),
        ["ToptHigh"] = ("Optimal Temperature (Upper Bound) - الحد الأعلى للنطاق الحراري الأمثل",
            "أعلى درجة حرارة لا يزال النمو عندها بكامل كفاءته - يبدأ الإجهاد الحراري بالظهور بعدها.",
            "°م",
            "محلل الباحث الخاص (GCSARcrops) - قيم عامة غير معايرة لـ Ghota 82 بعد",
            "نفس مسار ToptLow - عامل إجهاد مضاعِف يؤثر على كل الأطوار دفعة واحدة.",
            "خارج ترتيب توليف الصنف الروتيني عمدًا - راجع ملاحظة ToptLow"),
        ["TmaxThreshold"] = ("Maximum Threshold Temperature - درجة الحرارة القصوى المحدِّدة",
            "الحرارة التي يتوقف عندها النمو تمامًا (إجهاد حراري تام، Ks=0).",
            "°م",
            "محلل الباحث الخاص (GCSARcrops) - قيم عامة غير معايرة لـ Ghota 82 بعد",
            "نفس مسار ToptLow/ToptHigh - عامل إجهاد مضاعِف يؤثر على كل الأطوار دفعة واحدة.",
            "خارج ترتيب توليف الصنف الروتيني عمدًا - راجع ملاحظة ToptLow"),
        ["MaxRootDepth"] = ("Maximum Root Depth - عمق الجذر الأقصى",
            "أقصى عمق يبلغه الجذر خلال الموسم - يحدّ حجم موازنة المياه المتعددة الطبقات النشطة يوميًا (ينمو خطيًا بدلالة GDD حتى يكتمل عند الإزهار تقريبًا). منفصل عمدًا عن سماكة طبقات التربة - لا تُقلِّص التربة لتقييد الجذر، استخدم هذا الشريط مباشرة.",
            "سم",
            "CropSyst المعاير فعليًا لـ Ghota 82 (150سم)؛ تقديري للقمح",
            "يحدد حجم مستودع الماء والأزوت المتاح فعليًا للامتصاص - عمق أكبر يعني وصولًا لماء/أزوت أعمق، فيؤخّر ظهور الإجهاد المائي/الأزوتي زمنيًا، لا يُغيّر كفاءة الاستخدام الأساسية (RUE/WUE*) نفسها.",
            "المرحلة ٥ (استجابة الإجهاد) - مع Ncrit_slope، تحتاج معاملات مجهَدة، بعد استقرار مساري RUE/WUE*"),
        ["HarvestIndex"] = ("Harvest Index (Potential) - دليل الحصاد الكامن",
            "النسبة القصوى من الكتلة الحيوية الكلية التي تتحوّل إلى غلة حبية تحت ظروف مثلى (بلا إجهاد إنجابي) - ينخفض فعليًا بمقدار حساسية الإجهاد الإنجابي عند حدوث إجهاد وقت الإزهار/امتلاء الحبوب.",
            "نسبة (0-1)",
            "قيمة شائعة عمومًا للمحصول - غير معايرة لصنف بعينه بعد",
            "آخر حلقة في السلسلة: يحوّل الكتلة الحيوية النهائية (المُحدَّدة بكل المعاملات السابقة مجتمعة) مباشرة إلى غلة حبية بضرب بسيط - لا يؤثر على مسار النمو أو توقيته إطلاقًا، فقط على كيفية توزيع الناتج النهائي.",
            "المرحلة ٦ (الأخيرة) - عايِرها آخر شيء على معاملة بلا إجهاد، بعد ثبات كل ما سبق؛ تعديلها مبكرًا يُخفي أخطاء حقيقية في مسارات النمو"),
        ["BaseTemperatureC"] = ("Base Temperature - الحرارة القاعدية (Tbase)",
            "الحد الأدنى من درجة الحرارة التي يبدأ عنده تراكم الحرارة الفعّال لنمو المحصول (GDD). لا يحدث تراكم حراري فعّال دون هذه الدرجة.",
            "°م",
            "ذرة: 10°م (الاتفاقية العالمية USDA/Ohio State)؛ قمح: 3°م (Porter-Gawith 1995)",
            "يؤثر على توقيت جميع الأطوار الفينولوجية معاً — تغييره يُغيّر الموسم كله وليس طوراً واحداً. التأثير: Tbase أعلى = موسم أطول (تراكم أبطأ)؛ Tbase أقل = موسم أقصر.",
            "المرحلة ١ (الأطوار) — ابدأ بها قبل كل شيء، وعايِر Tbase أولاً قبل GDD الأطوار الفردية؛ خطأ هنا يُسبّب فارقاً متصاعداً ومنهجياً في جميع الأطوار معاً"),
        ["GDD_Emergence"] = ("GDD to Emergence - التراكم الحراري حتى الإنبات",
            "مجموع درجات الحرارة اليومية المتراكمة (فوق الحرارة القاعدية) اللازمة لظهور البادرة فوق سطح التربة.",
            "درجة-يوم (°م·يوم)",
            "نقطة انطلاق قابلة للتعديل - راجع النقاش المطوَّل حول معايرة الأطوار كقلب النموذج؛ ليست مرجعية نهائية من تجربة واحدة",
            "يحدد توقيت بداية كل شيء لاحق - خطأ هنا يتضخّم عبر كل الأطوار التالية لأنها جميعًا تُقاس من هذه النقطة تراكميًا.",
            "معايرة الأطوار - ابدأ من هنا دائمًا، أول عتبة تُثبَّت قبل بقية الأطوار"),
        ["GDD_Vegetative"] = ("GDD to Vegetative - التراكم الحراري حتى الطور الخضري",
            "التراكم الحراري الكلي (منذ البذار) حتى بداية الإشطاء: قمح/شعير = Zadoks Z21 (أول شطء جانبي ظاهر بجانب الساق الرئيسة)؛ ذرة = الورقة السادسة V6.",
            "درجة-يوم (°م·يوم)",
            "نقطة انطلاق قابلة للتعديل - غير معايَرة نهائيًا",
            "يحدد نافذة تأسيس الغطاء الورقي زمنيًا - يتفاعل مباشرة مع SLA/SeedlingBiomass (المرحلة ٢).",
            "معايرة الأطوار - بعد تثبيت الإنبات"),
        ["GDD_Flowering"] = ("GDD to Flowering - التراكم الحراري حتى الإزهار",
            "التراكم الحراري الكلي حتى الإزهار: قمح/شعير = Zadoks Z65 (منتصف الإزهار: الأنثرات ظاهرة على نصف السنابل، بعد طرد السنبلة Z59 بنحو 3-5 أيام)؛ ذرة = ظهور الحرير R1.",
            "درجة-يوم (°م·يوم)",
            "نقطة انطلاق قابلة للتعديل - غير معايَرة نهائيًا",
            "يحدد أيضًا اكتمال عمق الجذر الديناميكي (مرتبط بنفس العتبة في محركنا) - خطأ هنا يؤثر على توقيت الإزهار وسقف موازنة المياه معًا.",
            "معايرة الأطوار - بعد تثبيت الطور الخضري"),
        ["GDD_GrainFilling"] = ("GDD to Grain Filling - التراكم الحراري حتى امتلاء الحبوب",
            "التراكم الحراري الكلي حتى بداية امتلاء الحبة الفعلي: قمح/شعير = Z71 (طور الحبة المائية) أي بعد الإزهار بنحو أسبوع (≈100-120 درجة-يوم)؛ ذرة = R2-R3. (ليس الطور اللبني المتأخر Z75-77.)",
            "درجة-يوم (°م·يوم)",
            "نقطة انطلاق قابلة للتعديل - غير معايَرة نهائيًا",
            "يحدد نافذة الحساسية الإنجابية القصوى (تُستخدَم في حساب متوسط الإجهاد الإنجابي المؤثِّر على دليل الحصاد).",
            "معايرة الأطوار - بعد تثبيت الإزهار"),
        ["GDD_Maturity"] = ("GDD to Maturity - التراكم الحراري حتى النضج",
            "التراكم الحراري الكلي حتى النضج الفسيولوجي (أقصى وزن جاف للحبة) - عنده يتوقف التراكم الحيوي (يُجمَّد في محركنا). قمح/شعير = Z87: عنق السنبلة أصفر، الحبة صلبة لكن الظفر يترك فيها أثراً؛ بعده بنحو 10 أيام (Z91-92) تصبح الحبة صلبة لا يؤثر فيها الظفر = جهوزية الحصاد.",
            "درجة-يوم (°م·يوم)",
            "نقطة انطلاق قابلة للتعديل - غير معايَرة نهائيًا؛ راجع أيضًا DaysToHarvestReadyAfterMaturity لفترة التجفيف بعدها",
            "يحدد طول الموسم الكلي وسقف الكتلة الحيوية النهائية مباشرة - أهم عتبة GDD على الإطلاق للغلة النهائية.",
            "معايرة الأطوار - آخر عتبة، بعد تثبيت كل ما سبقها")
    };

    /// <summary>
    /// دليل المشاهدة الحقلية المطلوبة لتسجيل كل طور - مختلف باختلاف المحصول
    /// (علامات فيزيائية مختلفة جوهريًا بين الذرة والقمح لنفس اسم الطور).
    /// </summary>
    private static readonly Dictionary<GrowthStage, string> MaizeStageGuidance = new()
    {
        [GrowthStage.Sowing] = "تاريخ وضع البذور بالتربة - نقطة البداية لكل الحسابات الحرارية.",
        [GrowthStage.Emergence] = "ظهور البادرة فوق سطح التربة (خروج الكوليوبتيل) - أول ورقة حقيقية مرئية بوضوح.",
        [GrowthStage.Vegetative] = "بداية النمو الخضري النشط - عادة عند ظهور ٤-٦ أوراق حقيقية كاملة على النبات.",
        [GrowthStage.Flowering] = "خروج الحرير (Silking) من كوز الذرة، أو تطاير حبوب اللقاح من النورة المذكرة العلوية (Tasseling).",
        [GrowthStage.GrainFilling] = "بداية الطور اللبني للحبوب - عصر حبة من الكوز يُظهر سائلاً لبنيًا واضحًا.",
        [GrowthStage.Maturity] = "ظهور \"الطبقة السوداء\" (Black Layer) عند قاعدة الحبة - أو جفاف القنابع (أغلفة الكوز) بشكل واضح."
    };

    private static readonly Dictionary<GrowthStage, string> WheatStageGuidance = new()
    {
        [GrowthStage.Sowing] = "تاريخ وضع البذور بالتربة - نقطة البداية لكل الحسابات الحرارية.",
        [GrowthStage.Emergence] = "ظهور الورقة الأولى فوق سطح التربة بوضوح.",
        [GrowthStage.Vegetative] = "بداية الإشطاء (Tillering) - ظهور أشطاء جانبية واضحة من تاج النبات.",
        [GrowthStage.Flowering] = "الإزهار Z65: الأنثرات ظاهرة خارج الأزهار على نصف السنابل تقريباً (بعد طرد السنبلة Z59 بنحو 3-5 أيام).",
        [GrowthStage.GrainFilling] = "بداية امتلاء الحبة Z71 (الحبة المائية): بعد الإزهار بنحو أسبوع، الحبة منتفخة مملوءة سائلاً مائياً شفافاً.",
        [GrowthStage.Maturity] = "النضج الفسيولوجي Z87 (أقصى وزن جاف): عنق السنبلة أصفر والأغلفة تفقد خضرتها، والحبة صلبة داخل السنبلة لكن الظفر يترك فيها أثراً. (بعد ~10 أيام Z91-92 لا يؤثر الظفر = جهوزية الحصاد، ويحسبها النموذج تلقائياً.)"
    };

    private void PhenologyGrid_CellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex != _phenologyGrid.Columns.Count - 1) return; // عمود "؟" هو الأخير دائمًا
        if (e.RowIndex >= _phenologyObservations.Count) return;

        var stage = _phenologyObservations[e.RowIndex].Stage;
        var guidance = _cropFamily == CropFamily.Wheat ? WheatStageGuidance : MaizeStageGuidance;

        string message = guidance.TryGetValue(stage, out var text)
            ? text
            : "لا يتوفر دليل مشاهدة لهذا الطور بعد.";

        MessageBox.Show(this, message, $"دليل المشاهدة الحقلية: {stage} ({(_cropFamily == CropFamily.Wheat ? "قمح" : "ذرة")})",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ShowParameterInfo(string parameterKey)
    {
        if (!ParameterInfo.TryGetValue(parameterKey, out var info))
        {
            MessageBox.Show(this, "لا يتوفر شرح لهذا البارامتر بعد.", parameterKey);
            return;
        }

        string message =
            $"{info.FullName}{Environment.NewLine}{Environment.NewLine}" +
            $"المعنى: {info.Meaning}{Environment.NewLine}{Environment.NewLine}" +
            $"🌾 مساره إلى الغلة: {info.YieldPathway}{Environment.NewLine}{Environment.NewLine}" +
            $"🔢 أولوية التوليف: {info.CalibrationOrder}{Environment.NewLine}{Environment.NewLine}" +
            $"الوحدة: {info.Unit}{Environment.NewLine}{Environment.NewLine}" +
            $"المصدر: {info.Source}";

        MessageBox.Show(this, message, $"شرح البارامتر: {parameterKey}",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private Control BuildLaiOverrideSection()
    {
        var group = new GroupBox
        {
            Text = "⚙️ متقدم",
            AutoSize = true,
            Width = 660,
            Margin = new Padding(0, 10, 0, 10),
            Padding = new Padding(10),
            ForeColor = Theme.PrimaryDark,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold)
        };

        var inner = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true
        };

        _laiOverrideCheck = new CheckBox
        {
            Text = "تجاوز يدوي: تحديد LAI الابتدائي مباشرة (بدل اشتقاقه من SLA وكتلة البذرة)",
            AutoSize = true
        };

        var laiRow = new TableLayoutPanel
        {
            ColumnCount = 3,
            AutoSize = true,
            Width = 620,
            Visible = false,
            Margin = new Padding(0, 8, 0, 0)
        };
        laiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        laiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        laiRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));

        var laiLabel = new Label
        {
            Text = $"LAI الابتدائي{Environment.NewLine}(0.01 - 0.20)",
            AutoSize = true,
            RightToLeft = RightToLeft.No
        };
        _laiOverrideTrack = new TrackBar { Minimum = 1, Maximum = 20, TickStyle = TickStyle.None, Width = 320, Value = 5 };
        _laiOverrideValueLabel = new Label { Text = "0.05", AutoSize = true };

        _laiOverrideTrack.ValueChanged += (s, e) =>
        {
            double actual = _laiOverrideTrack.Value / 100.0;
            _laiOverrideValueLabel.Text = actual.ToString("0.00");
            if (_laiOverrideCheck.Checked)
                _workingCrop.InitialLeafAreaIndexAtEmergence = actual;
        };

        _laiOverrideCheck.CheckedChanged += (s, e) =>
        {
            laiRow.Visible = _laiOverrideCheck.Checked;
            // 0 يعني: اشتقاق تلقائي من SLA وكتلة البذرة (سلوك المحرك الافتراضي كما بنيناه)
            _workingCrop.InitialLeafAreaIndexAtEmergence = _laiOverrideCheck.Checked
                ? _laiOverrideTrack.Value / 100.0
                : 0.0;
        };

        laiRow.Controls.Add(laiLabel, 0, 0);
        laiRow.Controls.Add(_laiOverrideTrack, 1, 0);
        laiRow.Controls.Add(_laiOverrideValueLabel, 2, 0);

        inner.Controls.Add(_laiOverrideCheck);
        inner.Controls.Add(laiRow);
        group.Controls.Add(inner);
        return group;
    }

    private CheckBox _compareOptimalCheck = null!;
    private CheckBox _noNitrogenStressCheck = null!;
    private CheckBox _stopAtMaturityCheck = null!;
    private TrackBar _madTrack = null!;
    private Label _madWarningLabel = null!;
    private Label _madValueLabel = null!;
    private TableLayoutPanel _madRow = null!;

    private Control BuildSimulationOptionsContent()
    {
        var wrapper = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = false, Dock = DockStyle.Fill, AutoScroll = true };

        wrapper.Controls.Add(BuildSectionTitle("خيارات المحاكاة والمقارنة"));

        _compareOptimalCheck = new CheckBox
        {
            Text = "قارن بالسيناريو الأمثل بلا إجهاد مائي (جدولة ري تلقائية MAD)",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6)
        };

        _madRow = new TableLayoutPanel { ColumnCount = 3, AutoSize = true, Visible = false, Margin = new Padding(0, 0, 0, 8), Dock = DockStyle.Fill };
        _madRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 340));
        _madRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _madRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));

        var madLabel = new Label
        {
            Text = "عتبة تشغيل الري (إدارية) - أقل من عتبة إجهاد المحصول = بلا إجهاد",
            AutoSize = true,
            RightToLeft = RightToLeft.No,
            Dock = DockStyle.Fill
        };
        _madTrack = new TrackBar { Minimum = 5, Maximum = 80, TickStyle = TickStyle.None, Value = 15, Dock = DockStyle.Fill };
        _madTrack.MouseWheel += (s, e) => ((HandledMouseEventArgs)e).Handled = true;
        _madValueLabel = new Label { Text = "15%", AutoSize = true, RightToLeft = RightToLeft.No };
        _madWarningLabel = new Label
        {
            AutoSize = true,
            ForeColor = ColorTranslator.FromHtml("#c0392b"),
            Font = new Font("Segoe UI", 9f, FontStyle.Bold),
            Margin = new Padding(0, 4, 0, 4),
            Visible = false
        };

        void UpdateMadWarning()
        {
            double madFraction = _madTrack.Value / 100.0;
            // ⚠️ إصلاح ثغرة حقيقية اكتشفها الباحث: لو ضُبطت عتبة التشغيل الإدارية
            // أعلى من عتبة الإجهاد الفسيولوجية للمحصول، يحدث إجهاد حقيقي حتى داخل
            // السيناريو المُسمّى "بلا إجهاد" - يجب تحذير المستخدم بدل تركه يُفاجَأ
            // بفجوة غلة سالبة (السيناريو "الأمثل" أسوأ من الفعلي) كما حدث فعليًا.
            if (madFraction > _workingCrop.AllowableDepletionFraction)
            {
                _madWarningLabel.Text =
                    $"⚠️ تنبيه: هذه العتبة ({_madTrack.Value}%) أعلى من عتبة الإجهاد الفسيولوجي للمحصول الحالي " +
                    $"({_workingCrop.AllowableDepletionFraction * 100:F0}%) - قد يحدث إجهاد حقيقي حتى داخل السيناريو \"الأمثل\"، " +
                    "وقد تظهر فجوة غلة سالبة (الأمثل أسوأ من الفعلي). اخفض العتبة إن أردت ضمان بلا إجهاد فعليًا.";
                _madWarningLabel.Visible = true;
            }
            else
            {
                _madWarningLabel.Visible = false;
            }
        }
        _madTrack.ValueChanged += (s, e) => { _madValueLabel.Text = $"{_madTrack.Value}%"; UpdateMadWarning(); };

        _madRow.Controls.Add(madLabel, 0, 0);
        _madRow.Controls.Add(_madTrack, 1, 0);
        _madRow.Controls.Add(_madValueLabel, 2, 0);

        _noNitrogenStressCheck = new CheckBox
        {
            Text = "+ أضف تعزيزًا أزوتيًا تلقائيًا (بلا إجهاد أزوتي) - يكشف الاحتياج الكلي المثالي من N",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6),
            Visible = false
        };

        _compareOptimalCheck.CheckedChanged += (s, e) =>
        {
            _madRow.Visible = _compareOptimalCheck.Checked;
            _noNitrogenStressCheck.Visible = _compareOptimalCheck.Checked;
        };

        _stopAtMaturityCheck = new CheckBox
        {
            Text = "🌾 أوقف تلقائيًا عند الجهوزية للحصاد إن لم يوجد حدث \"حصاد\" صريح (عند إلغائه تنتهي المحاكاة بنهاية بيانات الطقس مع تنبيه)",
            AutoSize = true,
            MaximumSize = new Size(680, 0),
            Checked = true,
            Margin = new Padding(0, 10, 0, 6)
        };

        var hint = new Label
        {
            Text = "بعد ضبط الخيارات هنا، اضغط \"تشغيل المحاكاة\" في أسفل الشاشة (ظاهر دائمًا مهما كانت المجموعة المفتوحة).",
            AutoSize = true,
            ForeColor = Theme.TextSecondary,
            Margin = new Padding(0, 10, 0, 0)
        };

        wrapper.Controls.Add(_compareOptimalCheck);
        wrapper.Controls.Add(_madRow);
        wrapper.Controls.Add(_madWarningLabel);
        wrapper.Controls.Add(_noNitrogenStressCheck);
        wrapper.Controls.Add(_stopAtMaturityCheck);
        wrapper.Controls.Add(hint);
        return wrapper;
    }

    private Control BuildRunButton()
    {
        var button = new Button
        {
            Text = "▶  تشغيل المحاكاة",
            Height = 50,
            Dock = DockStyle.Top,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.Primary,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 13f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 10, 0, 10)
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Theme.PrimaryDark;
        button.Click += RunButton_Click;
        return button;
    }

    private Control BuildResultsBox()
    {
        var wrapper = new TableLayoutPanel { ColumnCount = 1, RowCount = 2, Dock = DockStyle.Fill, AutoSize = false };
        wrapper.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        wrapper.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        wrapper.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        _resultsBox = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            Dock = DockStyle.Fill,
            ScrollBars = ScrollBars.Vertical,
            Text = "اضغط \"تشغيل المحاكاة\" لرؤية النتائج هنا.",
            BackColor = Theme.SurfaceLight,
            ForeColor = Theme.TextPrimary,
            Font = new Font("Consolas", 12f),
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 0, 0, 10)
        };

        _exportButton = new Button
        {
            Text = "⬇  تصدير النتائج اليومية إلى CSV (لفتحه في اكسل)",
            Height = 36,
            Dock = DockStyle.Fill,
            Enabled = false,
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.SurfaceLight,
            ForeColor = Theme.PrimaryDark,
            Cursor = Cursors.Hand
        };
        _exportButton.FlatAppearance.BorderColor = Theme.BorderSoft;
        _exportButton.Click += ExportButton_Click;

        var nCurveButton = new Button
        {
            Text = "📈  استكشاف منحنى استجابة الأزوت (المحرك الحقيقي - قد يأخذ لحظات)",
            Height = 36,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 6, 0, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.SurfaceLight,
            ForeColor = Theme.PrimaryDark,
            Cursor = Cursors.Hand
        };
        nCurveButton.FlatAppearance.BorderColor = Theme.BorderSoft;
        nCurveButton.Click += NCurveButton_Click;

        var validationButton = new Button
        {
            Text = "📋  تقرير معايرة اختياري (R²/RMSE — يتطلب بيانات Ghota 82 الحقلية، لا ضروري للاستخدام العادي)",
            Height = 36,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 6, 0, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.SurfaceLight,
            ForeColor = Theme.PrimaryDark,
            Cursor = Cursors.Hand
        };
        validationButton.FlatAppearance.BorderColor = Theme.BorderSoft;
        validationButton.Click += ValidationButton_Click;

        var irrigationExportButton = new Button
        {
            Text = "📤  تصدير جدول الري المثالي (تواريخ وكميات - يتطلب تفعيل \"قارن بالسيناريو الأمثل\")",
            Height = 36,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 6, 0, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.SurfaceLight,
            ForeColor = Theme.PrimaryDark,
            Cursor = Cursors.Hand
        };
        irrigationExportButton.FlatAppearance.BorderColor = Theme.BorderSoft;
        irrigationExportButton.Click += IrrigationExportButton_Click;

        var diagnosisButton = new Button
        {
            Text = "🔍  تشخيص متقدم (يربط الفوارق المرصودة ببارامتر مُقترَح واتجاه التعديل)",
            Height = 36,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 6, 0, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = Theme.SurfaceLight,
            ForeColor = Theme.PrimaryDark,
            Cursor = Cursors.Hand
        };
        diagnosisButton.FlatAppearance.BorderColor = Theme.BorderSoft;
        diagnosisButton.Click += DiagnosisButton_Click;

        // تجميع أزرار التصدير والتقارير معًا بصريًا تحت عنوان موحَّد وإطار خفيف،
        // بدل تناثرها كأزرار منفصلة بلا سياق بصري يجمعها
        var actionsGroup = new Panel
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            Margin = new Padding(0, 6, 0, 0),
            Padding = new Padding(10, 8, 10, 10),
            BackColor = Theme.Background,
            BorderStyle = BorderStyle.FixedSingle
        };
        var actionsStack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = false, Dock = DockStyle.Fill };
        actionsStack.Controls.Add(new Label
        {
            Text = "🛠️ أدوات التحليل والتصدير",
            AutoSize = true,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            ForeColor = Theme.PrimaryDark,
            Margin = new Padding(0, 0, 0, 8)
        });
        actionsStack.Controls.Add(_exportButton);
        actionsStack.Controls.Add(nCurveButton);
        actionsStack.Controls.Add(validationButton);
        actionsStack.Controls.Add(irrigationExportButton);
        actionsStack.Controls.Add(diagnosisButton);
        actionsGroup.Controls.Add(actionsStack);

        wrapper.Controls.Add(_resultsBox, 0, 0);
        wrapper.Controls.Add(actionsGroup, 0, 1);
        return wrapper;
    }

    private void ValidationButton_Click(object? sender, EventArgs e)
    {
        try
        {
            var soil = new SoilProfile
            {
                Name = "مُدخَل من الواجهة",
                Layers = _soilLayers.ToList(),
                SoilOrganicNPercent = _soilProfile.SoilOrganicNPercent,
                FractionMineralizableN = _soilProfile.FractionMineralizableN
            };
            if (soil.Layers.Count == 0)
            {
                MessageBox.Show(this, "أضف طبقة تربة واحدة على الأقل أولاً.", "تنبيه");
                return;
            }

            var weather = _importedWeather ?? SampleData.BuildWeather();
            var site = new SiteLocation
            {
                Name = "مُدخَل من الواجهة",
                LatitudeDegrees = (double)_latitudeNumeric.Value,
                ElevationM = (double)_elevationNumeric.Value
            };
            var sowingDate = _sowingDatePicker.Value.Date;

            Cursor = Cursors.WaitCursor;
            var validation = CalibrationValidator.ValidateAgainstGhota82FieldTrial(_workingCrop, soil, weather, site, sowingDate);
            Cursor = Cursors.Default;

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("تقرير المعايرة (مقابل بيانات Ghota 82 الحقلية الحقيقية، n=16 معاملة):");
            sb.AppendLine($"{"الري",8}{"N",6}{"محاكاة",9}{"حقيقي",9}{"كتلة محاكاة",13}{"كتلة حقيقية",13}");
            foreach (var d in validation.Details)
                sb.AppendLine($"{d.IrrigationLevel + "%",8}{d.NitrogenKgHa,6:F0}{d.SimulatedYieldTHa,9:F2}{d.ObservedYieldTHa,9:F2}{d.SimulatedBiomassKgHa,13:F0}{d.ObservedBiomassKgHa,13:F0}");
            sb.AppendLine();
            sb.AppendLine($"الغلة:   R² = {validation.YieldR2:F2}   RMSE = {validation.YieldRmseTHa:F3} طن/هـ");
            sb.AppendLine($"الكتلة الحيوية: R² = {validation.BiomassR2:F2}   RMSE = {validation.BiomassRmseKgHa:F0} كغ/هـ");

            _resultsBox.Text = sb.ToString();
        }
        catch (Exception ex)
        {
            Cursor = Cursors.Default;
            MessageBox.Show(this, $"خطأ: {ex.Message}", "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void NCurveButton_Click(object? sender, EventArgs e)
    {
        try
        {
            var soil = new SoilProfile
            {
                Name = "مُدخَل من الواجهة",
                Layers = _soilLayers.ToList(),
                SoilOrganicNPercent = _soilProfile.SoilOrganicNPercent,
                FractionMineralizableN = _soilProfile.FractionMineralizableN
            };
            if (soil.Layers.Count == 0)
            {
                MessageBox.Show(this, "أضف طبقة تربة واحدة على الأقل أولاً.", "تنبيه");
                return;
            }

            var weather = _importedWeather ?? SampleData.BuildWeather();
            var management = _managementEvents.ToList();
            var site = new SiteLocation
            {
                Name = "مُدخَل من الواجهة",
                LatitudeDegrees = (double)_latitudeNumeric.Value,
                ElevationM = (double)_elevationNumeric.Value
            };
            var sowingDate = _sowingDatePicker.Value.Date;

            Cursor = Cursors.WaitCursor;
            var nLevels = new List<double> { 0, 50, 75, 100, 125, 150, 175, 200, 225, 250 };
            var curve = NitrogenResponseCurveAnalyzer.Explore(
                _workingCrop, soil, weather, management, site, sowingDate, nLevels);
            Cursor = Cursors.Default;

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("منحنى استجابة الأزوت (المحرك الحقيقي):");
            sb.AppendLine($"{"N (كغ/هـ)",10}{"الكتلة الحيوية",16}{"الغلة",10}{"NUE",8}");
            foreach (var r in curve)
                sb.AppendLine($"{r.TotalNKgHa,10:F0}{r.BiomassKgHa,16:F0}{r.YieldKgHa,10:F0}{r.Nue,8:F1}");

            _resultsBox.Text = sb.ToString();

            using var dialog = new SaveFileDialog
            {
                Filter = "ملفات CSV|*.csv",
                FileName = "nitrogen_response_curve.csv",
                Title = "احفظ منحنى استجابة الأزوت"
            };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                var lines = new List<string> { "TotalNKgHa,BiomassKgHa,YieldKgHa,NUE" };
                lines.AddRange(curve.Select(r =>
                    $"{r.TotalNKgHa:F0},{r.BiomassKgHa:F1},{r.YieldKgHa:F1},{r.Nue:F2}"));
                File.WriteAllLines(dialog.FileName, lines);
                MessageBox.Show(this, "تم الحفظ بنجاح.", "تم", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            Cursor = Cursors.Default;
            MessageBox.Show(this, $"خطأ: {ex.Message}", "خطأ", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>
    /// محرك تشخيص متقدم - قواعد مُستخلَصة من مواقف حقيقية واجهناها طوال الجلسات
    /// السابقة (لا افتراضات نظرية). كل قاعدة تربط نمطًا مرصودًا ببارامتر مُقترَح
    /// واتجاه التعديل، بلغة عادية - "الحلقة" التي ناقشناها بين الملاحظة والقرار.
    /// </summary>
    private void DiagnosisButton_Click(object? sender, EventArgs e)
    {
        if (_lastExportableResult == null || _lastExportableResult.DailyStates.Count == 0)
        {
            MessageBox.Show(this, "شغّل المحاكاة أولاً قبل طلب التشخيص.", "تنبيه");
            return;
        }

        var findings = new List<string>();
        var daily = _lastExportableResult.DailyStates;

        // ===== القاعدة ١+٢: أنماط فوارق الفينولوجيا (معزول مقابل متصاعد تدريجيًا) =====
        if (_phenologyObservations.Count >= 2)
        {
            var stageOrder = new[] { GrowthStage.Emergence, GrowthStage.Vegetative, GrowthStage.Flowering, GrowthStage.GrainFilling, GrowthStage.Maturity };
            var gaps = new List<(GrowthStage Stage, int GapDays)>();
            foreach (var stage in stageOrder)
            {
                var obs = _phenologyObservations.FirstOrDefault(o => o.Stage == stage);
                var predictedDay = daily.FirstOrDefault(d => d.Stage == stage);
                if (obs != null && predictedDay != null)
                    gaps.Add((stage, (int)(predictedDay.Date.Date - obs.ObservedDate.Date).TotalDays));
            }

            if (gaps.Count >= 3)
            {
                bool monotonicDrift = true;
                for (int i = 1; i < gaps.Count; i++)
                    if (Math.Abs(gaps[i].GapDays) < Math.Abs(gaps[i - 1].GapDays)) { monotonicDrift = false; break; }

                if (monotonicDrift && Math.Abs(gaps[^1].GapDays) > 10)
                {
                    findings.Add("📈 نمط: الفوارق تتصاعد تدريجيًا عبر كل الأطوار (لا طور واحد معزول) - " +
                        "يشير عادة لخطأ في BaseTemperatureC أو ThermalRequirements نفسها، لا نقطة انطلاق الغطاء الورقي. راجع الحرارة القاعدية أولاً.");
                }
                else
                {
                    var isolatedCandidates = gaps.Skip(1).Where(g => Math.Abs(g.GapDays) > 15).ToList();
                    bool emergenceIsSmall = gaps[0].GapDays is > -5 and < 5;
                    if (isolatedCandidates.Count > 0 && emergenceIsSmall)
                    {
                        var isolated = isolatedCandidates[0];
                        findings.Add($"📍 نمط: الإنبات دقيق، لكن فارقًا كبيرًا معزولًا عند {isolated.Stage} ({isolated.GapDays} يوم) - " +
                            "يشير عادة لخطأ في نقطة انطلاق الغطاء الورقي. جرّب SLA أو SeedlingBiomass (المرحلة ٢ في ترتيب التوليف).");
                    }
                }
            }
        }

        // ===== القاعدة ٣: تناقض منطقي بين الفعلي والأمثل =====
        if (_lastOptimalResult != null && _lastOptimalResult.FinalYieldKgHa < _lastExportableResult.FinalYieldKgHa)
        {
            findings.Add("⚠️ تناقض: غلة السيناريو \"الأمثل\" أقل من الفعلية - هذا مستحيل منطقيًا. " +
                "تحقّق أن عتبة MAD (شريط تبويب المحاكاة) أقل من عتبة الإجهاد الفسيولوجي للمحصول الحالي.");
        }

        // ===== القاعدة ٤: انهيار NDF متكرر =====
        int ndfCollapses = 0;
        for (int i = 1; i < daily.Count; i++)
            if (daily[i].NitrogenStressFactor < 0.05 && daily[i - 1].NitrogenStressFactor >= 0.05)
                ndfCollapses++;
        if (ndfCollapses >= 2)
        {
            findings.Add($"🟣 نمط: إجهاد أزوتي ينهار لصفر تقريبًا {ndfCollapses} مرات متكررة رغم تسميد مُجدوَل - " +
                "غالبًا توقيت لا كمية. فعِّل توزيعًا بحسب الطور الفينولوجي بدل أيام ثابتة.");
        }

        // ===== القاعدة ٥: "بداية باردة" - إجهاد مائي في الأيام الأولى فقط =====
        var firstTenDays = daily.Take(10).ToList();
        var restOfSeason = daily.Skip(10).ToList();
        if (firstTenDays.Count == 10 && restOfSeason.Count > 0)
        {
            double earlyAvgSwdf = firstTenDays.Average(d => d.WaterStressFactor);
            double restAvgSwdf = restOfSeason.Average(d => d.WaterStressFactor);
            if (earlyAvgSwdf < 0.85 && (restAvgSwdf - earlyAvgSwdf) > 0.10)
            {
                findings.Add($"🌱 نمط: إجهاد مائي في الأيام العشرة الأولى تحديدًا (SWDF={earlyAvgSwdf:F2}) ثم تحسّن واضح لاحقًا ({restAvgSwdf:F2}) - " +
                    "\"بداية باردة\" محتملة في جدولة الري. تحقّق من الرطوبة الابتدائية أو أول ريّة في الجدول.");
            }
        }

        // ===== القاعدة ٦: تنبيه عدم التطابق مع المرجعية العالمية (Ohio AGF-0101) =====
        // المراجع: Ohio State AGF-0101 (Abendroth 2011)؛ IFA (1992)؛ Ritchie-Hanway (1982)
        // مع تصحيح اتفاقية السقف الحراري (÷1.19 لمناخ حمص الصيفي)
        var gddWarnings = new List<string>();
        var gddReferenceRanges = new Dictionary<GrowthStage, (double Min, double Max, string Label)>
        {
            [GrowthStage.Emergence]   = (60, 150, "VE=100 Ohio"),
            [GrowthStage.Vegetative]  = (300, 700, "V6=592 Ohio"),
            [GrowthStage.Flowering]   = (800, 1500, "VT/R1=1420 Ohio"),
            [GrowthStage.GrainFilling]= (1000, 1800, "R3=1830 Ohio"),
            [GrowthStage.Maturity]    = (1500, 3000, "R6=2650 Ohio")
        };
        foreach (var (stage, (min, max, label)) in gddReferenceRanges)
        {
            if (_workingCrop.ThermalRequirements.TryGetValue(stage, out var gdd))
            {
                if (gdd < min || gdd > max)
                    gddWarnings.Add($"  {stage}: {gdd:F0} خارج النطاق المرجعي ({min}-{max}) [{label} ÷ 1.19]");
            }
        }
        if (gddWarnings.Count > 0)
            findings.Add("📚 تنبيه: عتبات GDD التالية تتجاوز النطاقات المرجعية (Ohio AGF-0101 مُصحَّحة للاتفاقية المحلية):\n"
                + string.Join(Environment.NewLine, gddWarnings)
                + "\nراجع CALIBRATION_GUIDE.md — قد تكون صحيحة لصنفك المحدد، لكن تستحق التحقق.");

        if (findings.Count == 0)
        {
            MessageBox.Show(this, "لم يُرصَد أي نمط من الأنماط المعروفة حاليًا في هذه التشغيلة - النتائج تبدو متّسقة.",
                "تشخيص متقدم", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        MessageBox.Show(this, string.Join(Environment.NewLine + Environment.NewLine, findings),
            "🔍 تشخيص متقدم", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void IrrigationExportButton_Click(object? sender, EventArgs e)
    {
        if (_lastOptimalResult == null)
        {
            MessageBox.Show(this, "شغّل المحاكاة أولاً مع تفعيل \"قارن بالسيناريو الأمثل\" لإنتاج جدول الري المثالي.",
                "تنبيه", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Filter = "ملفات CSV|*.csv",
            FileName = "ideal_irrigation_schedule.csv",
            Title = "احفظ جدول الري المثالي"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            var irrigationDays = _lastOptimalResult.DailyStates.Where(d => d.IrrigationAppliedMm > 0.01).ToList();
            var lines = new List<string> { "Date,IrrigationMm,CumulativeGDD,Stage" };
            lines.AddRange(irrigationDays.Select(d =>
                $"{d.Date:yyyy-MM-dd},{d.IrrigationAppliedMm:F1},{d.CumulativeGDD:F0},{d.Stage}"));
            lines.Add("");
            lines.Add($"Total irrigation events,{irrigationDays.Count}");
            lines.Add($"Total irrigation (mm),{irrigationDays.Sum(d => d.IrrigationAppliedMm):F1}");
            lines.Add($"Total irrigation (m3/ha),{irrigationDays.Sum(d => d.IrrigationAppliedMm) * 10.0:F0}");

            File.WriteAllLines(dialog.FileName, lines);
            MessageBox.Show(this, $"تم تصدير جدول الري المثالي ({irrigationDays.Count} حدثًا) إلى:{Environment.NewLine}{dialog.FileName}",
                "تم التصدير", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"فشل التصدير: {ex.Message}", "خطأ",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ExportButton_Click(object? sender, EventArgs e)
    {
        if (_lastExportableResult == null) return;

        using var dialog = new SaveFileDialog
        {
            Filter = "ملفات CSV|*.csv",
            FileName = "daily_results.csv",
            Title = "احفظ النتائج اليومية"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            DailyResultsCsvExporter.Export(_lastExportableResult, dialog.FileName);
            MessageBox.Show(this, $"تم التصدير بنجاح إلى:{Environment.NewLine}{dialog.FileName}",
                "تم التصدير", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"فشل التصدير: {ex.Message}", "خطأ",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>
    /// تحقّق منطقي بسيط قبل التشغيل: هل تواريخ المشاهدات الحقلية معقولة؟ (بعد
    /// تاريخ البذار، وبترتيب زمني يطابق الترتيب الطبيعي للأطوار). لا يمنع
    /// التشغيل - فقط يُنبِّه، لأن حالات استثنائية حقيقية ممكنة (مثلًا مشاهدة
    /// واحدة فقط مُدخَلة).
    /// </summary>
    private List<string> ValidatePhenologyObservations(DateTime sowingDate)
    {
        var issues = new List<string>();

        foreach (var obs in _phenologyObservations)
        {
            if (obs.ObservedDate.Date < sowingDate)
                issues.Add($"• {obs.Stage}: التاريخ ({obs.ObservedDate:yyyy-MM-dd}) قبل تاريخ البذار ({sowingDate:yyyy-MM-dd}) - غير منطقي.");
        }

        var expectedOrder = new[]
        {
            GrowthStage.Emergence, GrowthStage.Vegetative, GrowthStage.Flowering,
            GrowthStage.GrainFilling, GrowthStage.Maturity
        };

        DateTime? previousDate = null;
        GrowthStage? previousStage = null;
        foreach (var stage in expectedOrder)
        {
            var obs = _phenologyObservations.FirstOrDefault(o => o.Stage == stage);
            if (obs == null) continue;

            if (previousDate.HasValue && obs.ObservedDate.Date < previousDate.Value)
                issues.Add($"• {stage} ({obs.ObservedDate:yyyy-MM-dd}) قبل {previousStage} ({previousDate:yyyy-MM-dd}) - ترتيب زمني غير منطقي.");

            previousDate = obs.ObservedDate.Date;
            previousStage = stage;
        }

        return issues;
    }

    private void RunButton_Click(object? sender, EventArgs e)
    {
        try
        {
            // ⚠️ إصلاح خلل حقيقي: تعديل خلية قائمة منسدلة (كالطور في جدول المشاهدات)
            // لا يُحفَظ في البيانات الفعلية إلا بعد إنهاء التحرير - إجبار كل الجداول
            // على حفظ أي تعديل معلَّق قبل قراءة أي قيمة منها، وإلا فالتحقّق والتشغيل
            // كلاهما قد يستخدمان قيمًا قديمة إن ضُغِط "تشغيل" مباشرة بعد التعديل.
            _soilGrid.EndEdit();
            _managementGrid.EndEdit();
            _phenologyGrid.EndEdit();

            var soil = new SoilProfile
            {
                Name = "مُدخَل من الواجهة",
                Layers = _soilLayers.ToList(),
                SoilOrganicNPercent = _soilProfile.SoilOrganicNPercent,
                FractionMineralizableN = _soilProfile.FractionMineralizableN
            };
            if (soil.Layers.Count == 0)
            {
                _resultsBox.Text = "أضف طبقة تربة واحدة على الأقل قبل التشغيل.";
                return;
            }

            var weather = _importedWeather ?? SampleData.BuildWeather();
            var management = _managementEvents.ToList();
            var site = new SiteLocation
            {
                Name = "مُدخَل من الواجهة",
                LatitudeDegrees = (double)_latitudeNumeric.Value,
                ElevationM = (double)_elevationNumeric.Value
            };
            var sowingDate = _sowingDatePicker.Value.Date;

            if (_phenologyObservations.Count > 0)
            {
                var issues = ValidatePhenologyObservations(sowingDate);
                if (issues.Count > 0)
                {
                    string message = "تحقّق من المشاهدات الحقلية قبل المتابعة:" + Environment.NewLine + Environment.NewLine +
                        string.Join(Environment.NewLine, issues) + Environment.NewLine + Environment.NewLine +
                        "هل تريد المتابعة رغم ذلك؟";
                    var choice = MessageBox.Show(this, message, "تنبيه - مشاهدات حقلية",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (choice == DialogResult.No) return;
                }
            }

            var engine = new SimulationEngine();
            var result = engine.RunSimulation(_workingCrop, soil, weather, management, site, sowingDate,
                stopAtMaturityIfNoHarvestEvent: _stopAtMaturityCheck.Checked);

            if (!result.Success)
            {
                _resultsBox.Text = $"فشلت المحاكاة: {result.ErrorMessage}";
                return;
            }

            double avgSwdf = result.DailyStates.Count > 0
                ? result.DailyStates.Average(d => d.WaterStressFactor)
                : 0.0;
            double avgNdf = result.DailyStates.Count > 0
                ? result.DailyStates.Average(d => d.NitrogenStressFactor)
                : 0.0;
            double avgThermal = result.DailyStates.Count > 0
                ? result.DailyStates.Average(d => d.ThermalStressFactor)
                : 0.0;

            // تنبيه الأزوت: متوسط معامل الأزوت خلال الإزهار وملء الحبوب (يحدد دليل الحصاد) دون 0.5 = غلة محدودة بالأزوت
            var reproDays = result.DailyStates
                .Where(d => d.Stage == GrowthStage.Flowering || d.Stage == GrowthStage.GrainFilling).ToList();
            string nLimitText = "";
            if (reproDays.Count > 0)
            {
                double ndfRepro = reproDays.Average(d => d.NitrogenStressFactor);
                if (ndfRepro < 0.5)
                    nLimitText = $"⚠️ الغلة محدودة بالأزوت: متوسط معامل الأزوت في الإزهار وملء الحبوب {ndfRepro:F2}. " +
                                 "زد النترات الابتدائية أو التسميد، وراجع NORGP وFMIN في تبويب التربة." + Environment.NewLine;
            }

            double totalNAppliedForNue = management
                .Where(m => m.Type == ManagementEventType.Fertilization)
                .Sum(m => m.AmountKgNHa);
            double nue = totalNAppliedForNue > 0 ? result.FinalYieldKgHa / totalNAppliedForNue : 0.0;

            string weatherSourceNote = _importedWeather != null
                ? $"طقس مستورَد ({_importedWeather.Count} يوم)"
                : "طقس توضيحي افتراضي (لم يُستورَد ملف)";

            string comparisonText = "";
            SimulationResult? optimalResultForExport = null;
            if (_compareOptimalCheck.Checked)
            {
                // ✅ التعريف الصحيح للسيناريو الأمثل (إغلاق مشروع الذرة):
                // الإمكانية الكامنة = حد إنتاجية المحصول في هذا المناخ وهذه التربة فقط.
                // لا علاقة لها بأي ظروف أولية أو إدارية أو ري أو تسميد من المستخدم.
                // المُجدوِل التلقائي يُوفّر مياهاً وN مثاليين تماماً من الصفر.
                var optimalCrop = _workingCrop.Clone();
                optimalCrop.AutoIrrigationTriggerFraction = Math.Min(0.30, optimalCrop.AllowableDepletionFraction);
                bool alsoNoNitrogenStress = _noNitrogenStressCheck.Checked;

                // السيناريو الأمثل: ري تلقائي + تسميد المستخدم كحد أدنى + تعزيز N تلقائي
                // قائمة فارغة كانت تُعطي N أقل من الجدول اليدوي → سيناريو أمثل < فعلي
                var optimalManagement = management
                    .Where(m => m.Type != ManagementEventType.Irrigation)
                    .ToList();

                var optimalResult = engine.RunSimulation(
                    optimalCrop, soil, weather, optimalManagement, site, sowingDate,
                    useAutomaticNoStressIrrigation: true,
                    useAutomaticNoStressNitrogen: true, // دائماً — لا إجهاد N في السيناريو الأمثل
                    stopAtMaturityIfNoHarvestEvent: _stopAtMaturityCheck.Checked);
                optimalResultForExport = optimalResult;
                _lastOptimalResult = optimalResult;

                if (optimalResult.Success)
                {
                    double gapKgHa = optimalResult.FinalYieldKgHa - result.FinalYieldKgHa;
                    double gapPct = result.FinalYieldKgHa > 0 ? gapKgHa / result.FinalYieldKgHa * 100.0 : 0.0;
                    string scenarioTitle = alsoNoNitrogenStress
                        ? "السيناريو الأمثل بلا إجهاد مائي وأزوتي معًا (الإمكانية الكامنة)"
                        : "السيناريو الأمثل بلا إجهاد مائي";

                    comparisonText =
                        $"{Environment.NewLine}--- {scenarioTitle} ---{Environment.NewLine}" +
                        $"غلة السيناريو الأمثل: {optimalResult.FinalYieldKgHa:F0} كغ/هـ (~{optimalResult.FinalYieldKgHa / 1000:F2} طن/هـ){Environment.NewLine}" +
                        $"فجوة الغلة (الأمثل - الفعلي): {gapKgHa:F0} كغ/هـ ({gapPct:F1}٪ أعلى من الجدول الحالي){Environment.NewLine}";

                    if (alsoNoNitrogenStress)
                    {
                        double currentTotalN = management
                            .Where(m => m.Type == ManagementEventType.Fertilization)
                            .Sum(m => m.AmountKgNHa);
                        double trueOptimalTotalN = currentTotalN + optimalResult.TotalAutoAppliedNitrogenKgHa;
                        comparisonText +=
                            $">>> الاحتياج الأزوتي الكلي المثالي: {trueOptimalTotalN:F0} كغ N/هـ " +
                            $"({currentTotalN:F0} مُجدوَل + {optimalResult.TotalAutoAppliedNitrogenKgHa:F0} تعزيز تلقائي){Environment.NewLine}" +
                            $"(مقابل {currentTotalN:F0} كغ N/هـ المُجدولة حاليًا فقط)";
                    }
                    else
                    {
                        comparisonText += "(الفجوة تعكس هامش إدارة الري فقط - جدول التسميد ثابت في التشغيلتين معًا)";
                    }
                }
                else
                {
                    comparisonText = $"{Environment.NewLine}فشل تشغيل السيناريو الأمثل: {optimalResult.ErrorMessage}{Environment.NewLine}";
                }
            }

            string phenologyComparisonText = "";
            if (_phenologyObservations.Count > 0)
            {
                var lines = new List<string> { $"{Environment.NewLine}--- مقارنة الأطوار: مُشاهَد حقليًا مقابل مُتنبَّأ به ---" };
                foreach (var obs in _phenologyObservations)
                {
                    var predicted = result.DailyStates.FirstOrDefault(d => d.Stage == obs.Stage);
                    if (predicted == null)
                    {
                        lines.Add($"{obs.Stage}: لم يصل المحصول لهذا الطور في المحاكاة");
                        continue;
                    }
                    int diffDays = (predicted.Date.Date - obs.ObservedDate.Date).Days;
                    string diffText = diffDays == 0 ? "تطابق تام"
                        : diffDays > 0 ? $"المحرك متأخر بـ {diffDays} يوم"
                        : $"المحرك مبكر بـ {-diffDays} يوم";
                    lines.Add($"{obs.Stage}: مُشاهَد {obs.ObservedDate:yyyy-MM-dd}  |  مُتنبَّأ {predicted.Date:yyyy-MM-dd}  ({diffText})");
                }
                phenologyComparisonText = string.Join(Environment.NewLine, lines) + Environment.NewLine;
            }

            var firstStressDate = FindFirstNitrogenStressDate(result);
            string fertilizationHintText = firstStressDate.HasValue
                ? $"💡 توصية: أقرب تاريخ متوقَّع لبدء إجهاد أزوتي حقيقي (يستحق دفعة تسميد جديدة قبله): {firstStressDate:yyyy-MM-dd} - يظهر أيضًا كعلامة على رسم عوامل الإجهاد.{Environment.NewLine}"
                : "";

            // ✅ إنتاجية المياه (WP*/AquaCrop، FAO-56) - راجع النقاش المطوَّل مع الباحث
            // 1مم على 1هـ = 10 م³/هـ، لذا كغ/هـ ÷ (مم×10 م³/هـ) = كغ/م³
            double wpActual = result.TotalActualEvapotranspirationMm > 1e-6
                ? result.FinalYieldKgHa / (result.TotalActualEvapotranspirationMm * 10.0)
                : 0.0;
            string waterProductivityText =
                $"💧 إنتاجية المياه (WP الفعلية): {wpActual:F2} كغ غلة/م³ ماء مُستهلَك (نتح+تبخر){Environment.NewLine}";

            if (optimalResultForExport != null)
            {
                double referenceBiomassDensity = optimalResultForExport.TotalTranspirationPathBiomassKgHa / 10000.0;
                waterProductivityText +=
                    $"🌿 الكثافة الحيوية المرجعية (WP*، من السيناريو الأمثل بلا إجهاد، مسار النتح فقط): {referenceBiomassDensity:F2} كغ/م²{Environment.NewLine}";
            }

            // الحصاد حدث ملزم: نعرض مصدره وتاريخه وتنبيهاته بجانب الغلة، كي لا تُقرأ غلة مخفَّضة
            // بسبب حصاد مبكر على أنها غلة منخفضة (قاعدة امتلاء الحبوب: صفر قبل الإزهار → 1 عند النضج)
            string harvestSourceText = result.HarvestSource switch
            {
                HarvestSource.Explicit => "حدث حصاد صريح",
                HarvestSource.AutoAtReadiness => "إيقاف تلقائي عند الجهوزية للحصاد",
                _ => "نهاية بيانات الطقس (لم يُحدَّد حصاد)"
            };
            string harvestText = result.HarvestDate.HasValue
                ? $"الحصاد: {result.HarvestDate.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)} — {harvestSourceText}" +
                  (result.HarvestedBeforeMaturity ? $" — امتلاء الحبوب {result.GrainFillProgressAtHarvest:P0}" : "") + Environment.NewLine
                : "";
            if (result.Warnings.Count > 0)
                harvestText += string.Concat(result.Warnings.Select(w => "⚠️ " + w + Environment.NewLine));

            _resultsBox.Text =
                harvestText +
                $"الكتلة الحيوية النهائية: {result.FinalBiomassKgHa:F0} كغ/هـ{Environment.NewLine}" +
                $"الغلة المتوقعة: {result.FinalYieldKgHa:F0} كغ/هـ (~{result.FinalYieldKgHa / 1000:F2} طن/هـ){Environment.NewLine}" +
                $"كفاءة استخدام الأزوت (NUE): {nue:F1} كغ غلة/كغ N (إجمالي N مُطبَّق: {totalNAppliedForNue:F0} كغ/هـ){Environment.NewLine}" +
                waterProductivityText +
                $"متوسط إجهاد الماء: {avgSwdf:F2}  (1.00 = بدون إجهاد){Environment.NewLine}" +
                $"متوسط إجهاد الأزوت: {avgNdf:F2}  (1.00 = بدون إجهاد){Environment.NewLine}" +
                $"متوسط الإجهاد الحراري: {avgThermal:F2}  (1.00 = بدون إجهاد){Environment.NewLine}" +
                nLimitText +
                fertilizationHintText +
                comparisonText + phenologyComparisonText + Environment.NewLine +
                $"مصدر الطقس المستخدَم: {weatherSourceNote}{Environment.NewLine}" +
                $"عدد طبقات التربة: {soil.Layers.Count}{Environment.NewLine}" +
                $"عدد أحداث الري/التسميد: {management.Count}{Environment.NewLine}{Environment.NewLine}" +
                "كل المدخلات أعلاه (الموقع، التربة، الطقس، الري والتسميد، معاملات المحصول) حقيقية وقابلة للتعديل الآن." +
                $"{Environment.NewLine}{Environment.NewLine}نسخة البرنامج: {AppVersion} | بناء: {BuildStamp()} (اذكرها عند إرسال أي ملاحظة)";

            // يُصدَّر السيناريو الأمثل إن حُسِب (هذا ما يريده الباحث للتدقيق اليومي)،
            // وإلا فالسيناريو الفعلي العادي
            _lastExportableResult = optimalResultForExport ?? result;
            _exportButton.Enabled = true;
            _lastSoilForCharts = soil;
            // ⚠️ إصلاح خلل حقيقي: الرسوم البيانية كانت تُفضِّل عرض السيناريو الأمثل
            // (إن كان محسوبًا) بدل الفعلي - ما يجعل تعديل جدول الري اليدوي بلا أي
            // أثر مرئي في الرسوم طالما "قارن بالسيناريو الأمثل" مفعَّل. الرسوم الآن
            // تعرض دائمًا السيناريو الفعلي - السيناريو الأمثل يبقى في نص المقارنة
            // وزر التصدير المخصَّص فقط.
            UpdateCharts(result);
        }
        catch (Exception ex)
        {
            _resultsBox.Text = $"خطأ غير متوقع: {ex.Message}";
        }
    }

    private static int ScaleToTrackBar(double value, double min, double max)
    {
        if (max <= min) return 0;
        double fraction = (value - min) / (max - min);
        return (int)Math.Clamp(Math.Round(fraction * 1000), 0, 1000);
    }

    /// <summary>يُبذر الأصناف المرجعية عند أول تشغيل — UPSERT لا يُكرِّر</summary>
    private void SeedReferenceVarieties()
    {
        var varieties = new[]
        {
            (SampleData.BuildCropParameters(),              "ذرة حبوب متوسطة — IFA (1992)"),
            (SampleData.BuildEarlyMaizeCropParameters(),   "ذرة حبوب مبكرة — IFA (1992)"),
            (SampleData.BuildLateMaizeCropParameters(),    "ذرة حبوب متأخرة — IFA (1992)"),
            (SampleData.BuildSilageMaizeCropParameters(),  "ذرة علفية — IFA (1992)"),
            (SampleData.BuildSweetCornCropParameters(),    "ذرة حلوة — IFA (1992)"),
            (SampleData.BuildWhiteMaizeCropParameters(),   "ذرة بيضاء — IFA (1992)"),
            (SampleData.BuildDurumWheatCropParameters(),   "قمح قاسي شتوي — ICARDA؛ Ritchie-Otter (1985)"),
            (SampleData.BuildBreadWheatCropParameters(),   "قمح طري شتوي — ICARDA؛ Porter-Gawith (1999)"),
            (SampleData.BuildBarleyCropParameters(),       "شعير شتوي — FAO؛ Ritchie-Otter (1985)"),
            (SampleData.BuildSham7WheatCropParameters(),     "قمح قاسي — معايرة حقلية (سلمية 2016-2018)، 3 مواسم"),
        };
        foreach (var (p, source) in varieties)
            _db.SaveCultivar(new CultivarRecord(
                p.CropName, p.CultivarName, p,
                Source: source,
                CalibrationDate: "2025-01-01",
                Notes: "قيم مرجعية عالمية — نقطة انطلاق للمعايرة"));
    }

    private IEnumerable<T> GetAllControls<T>(Control? parent = null) where T : Control
    {
        parent ??= this;
        foreach (Control ctrl in parent.Controls)
        {
            if (ctrl is T t) yield return t;
            foreach (var child in GetAllControls<T>(ctrl))
                yield return child;
        }
    }
}

/// <summary>
/// زر بطاقة مرسوم يدوياً: عنوان وسطر فرعي اختياري، بمحاذاة RTL.
/// يرسم بـTextRenderer (GDI) فيدعم الرموز التعبيرية والعربية بلا قصّ، وبلا اعتماد على "\n" داخل نص الزر
/// (الذي كان يُخفي السطر الثاني).
/// </summary>
internal sealed class CardButton : Button
{
    public string Title { get => Text; set => Text = value; }
    public string Subtitle { get; set; } = "";
    public Color NormalBack { get; set; } = Theme.SurfaceLight;
    public Color HoverBack { get; set; } = Theme.Glow;
    public Color EdgeColor { get; set; } = Theme.BorderSoft;
    public Color TitleColor { get; set; } = Theme.PrimaryDark;
    public Color SubtitleColor { get; set; } = Theme.TextSecondary;

    private bool _hover;
    private bool _down;

    public CardButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        RightToLeft = RightToLeft.No;
        DoubleBuffered = true;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs pe)
    {
        var g = pe.Graphics;
        var back = _down ? ControlPaint.Dark(HoverBack, 0.05f) : _hover ? HoverBack : NormalBack;
        using (var b = new SolidBrush(back)) g.FillRectangle(b, ClientRectangle);
        using (var pen = new Pen(EdgeColor, 1f)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);

        var area = Rectangle.Inflate(ClientRectangle, -16, -4);
        const TextFormatFlags flags = TextFormatFlags.Right | TextFormatFlags.RightToLeft | TextFormatFlags.NoPadding
            | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;

        using var subFont = new Font(Font.FontFamily, Math.Max(8.5f, Font.Size - 2.5f), FontStyle.Regular);
        int titleH = TextRenderer.MeasureText(g, Title, Font, new Size(area.Width, 0), flags).Height;
        bool hasSub = !string.IsNullOrEmpty(Subtitle);
        int subH = hasSub ? TextRenderer.MeasureText(g, Subtitle, subFont, new Size(area.Width, 0), flags).Height : 0;
        int gap = hasSub ? 3 : 0;
        int top = area.Y + Math.Max(0, (area.Height - (titleH + gap + subH)) / 2);

        TextRenderer.DrawText(g, Title, Font, new Rectangle(area.X, top, area.Width, titleH), TitleColor, flags);
        if (hasSub)
            TextRenderer.DrawText(g, Subtitle, subFont, new Rectangle(area.X, top + titleH + gap, area.Width, subH), SubtitleColor, flags);
    }
}

