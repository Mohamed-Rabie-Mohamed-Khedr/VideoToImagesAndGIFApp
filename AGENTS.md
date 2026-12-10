# AGENTS.md

## نظرة عامة
تطبيق Avalonia يحوّل فيديو إلى (أ) صور في مجلد جديد أو (ب) GIF، عبر FFmpeg، ويعمل على Windows و Linux من كود واحد. المعالجة streaming بالكامل بدون تحميل الفريمات في الذاكرة. ثلاثة مشاريع: واجهة فقط في `VideoToImagesAndGIFApp` وكل المنطق (Models / Services / ViewModels) في DLL مستقل `VideoToImagesAndGIFApp.Core`، والاتجاه: `View ← ViewModel ← Services ← Models`. الواجهة dashboard بعمودين: يسار DropZone وصف القص وشريط التقدم والحالة، يمين إعدادات الإخراج وأزرار العمل.

## التقنيات
- .NET 10 و C# 14: Nullable، file-scoped namespaces، records للـ Models، async/await مع CancellationToken.
- Avalonia 12 (FluentTheme + Inter) مع compiled bindings افتراضياً: كل `{Binding}` يحتاج `x:DataType` في نطاقه.
- MVVM عبر CommunityToolkit.Mvvm فقط (ObservableProperty / RelayCommand)، بدون DI container.
- الألوان الأساسية (اللون المميّز `#FFB224` و`Ink`/`Surface`/`Muted`) وتجاوزات `Slider*` في `Window.Resources` داخل `MainWindow.axaml`، والأنماط العامة في `Theme.axaml`.
- `ffmpeg` و`ffprobe` يُبحث عنهما أولاً في PATH ثم يُحمَّلان إلى `Path.GetTempPath()` عند أول تشغيل إن لم يكونا موجودين (zip على Windows و tar.xz على Linux)، والاستدعاء مباشرة عبر `Process` بدون مكتبات وسيطة.
- اللغة والثيم: ملفات `Strings.*.axaml` تُحمَّل كـ EmbeddedResource عبر `AvaloniaRuntimeXamlLoader` (الأسماء صريحة في csproj مع `WithCulture="false"` لأن `en`/`ar` في اسم الملف تُولّد satellite assembly)، وتبديل اللغة يستبدل المورد ويغيّر `FlowDirection`.
- نافذة التطبيق تحمل `AssemblyName` بمسافات (`Video To Images And GIF.exe`)، لذا لا تُستخدم أصلاً `avares://` لملفات المشروع — كل الموارد (Theme و Strings) تُحمَّل من `EmbeddedResource` عبر `AvaloniaRuntimeXamlLoader`.

## هيكل المجلدات
```
VideoToImagesAndGIFApp/
├── AGENTS.md
├── VideoToImagesAndGIFApp.slnx
├── .github/workflows/appimage.yml    بناء AppImage على Ubuntu
├── VideoToImagesAndGIFApp/          واجهة Avalonia فقط
│   ├── VideoToImagesAndGIFApp.csproj
│   ├── Program.cs                   نقطة الدخول
│   ├── App.axaml / App.axaml.cs     composition root: ربط Translate و LanguageChanged و PickFile فقط
│   ├── Views/         MainWindow.axaml و DropZone.cs
│   └── Resources/     Strings.ar.axaml و Strings.en.axaml و Theme.axaml (EmbeddedResource)
├── VideoToImagesAndGIFApp.Core/     DLL لكل المنطق
│   ├── VideoToImagesAndGIFApp.Core.csproj
│   ├── Models/        records + enums
│   ├── Services/      FfmpegService (ffprobe + ffmpeg) و ArgsBuilder (دالة نقية) و SettingsStore
│   └── ViewModels/    MainViewModel
└── VideoToImagesAndGIFApp.Tests/
    └── ArgsBuilderTests.cs    اختبار واحد لـ ArgsBuilder وحساب FPS
```

## قواعد الكود (إلزامية)
- بدون أي تعليقات في ملفات الكود.
- بدون validation أو شروط لا يمكن أن تتحقق.
- أقل عدد ممكن من الملفات والسطور، وحل بسيط وفعّال.
- بدون منطق في Code-behind (يُسمح فقط بـ `InitializeComponent`، وفي `App.axaml.cs` ربط الـ composition root فقط: Translate و LanguageChanged و PickFile).
- لا تحميل فريمات في الذاكرة، وكل المعالجة streaming عبر FFmpeg.
- ألوان وتباعد ثابتة: الأساسية في `Window.Resources` بـ `MainWindow.axaml` والأنماط في `Theme.axaml`.

## أوامر
- Build: `dotnet build VideoToImagesAndGIFApp.slnx` — يجب أن يكون بدون أي warnings.
- Run: `dotnet run --project VideoToImagesAndGIFApp`
- Test: `dotnet test`

## المواصفات الوظيفية
- اختيار الفيديو عبر Browse أو Drag & Drop، ودعم كل الصيغ عبر FFmpeg.
- عرض معلومات الفيديو: المدة، الأبعاد، FPS.
- وضع الإخراج: Images أو GIF.
- التحكم في عدد الفريمات بطريقتين: FPS ثابت، أو عدد الصور الكلي (FPS = العدد ÷ المدة مع `-frames:v`).
- الجودة: Slider من 1 إلى 100:
  - Images: الصيغة PNG / JPG / WEBP، والجودة تؤثر على JPG (`-q:v`) و WEBP (`-quality`).
  - GIF: الجودة تتحكم في عدد الألوان (`palettegen` / `paletteuse`)، مع اختيار Width بالبكسل أو Original.
- الصور تُحفظ في مجلد جديد بجانب الفيديو باسم `<VideoName>_frames` (لو موجود يُضاف رقم)، والملفات `frame_00001`.
- Progress bar حقيقي من `-progress pipe:1` أسفل العمود الأيسر مع نقطة حالة ملوّنة (رمادي جاهز / أخضر نجاح / برتقالي إلغاء / أحمر فشل) ونص الحالة والنسبة المئوية، وأزرار العمل مكدّسة في العمود الأيمن بتبديل `IsVisible`: Start عند الراحة، Cancel أثناء التشغيل، Open بعد النجاح، ويفتح المجلد تلقائياً عند نجاح التحويل.
- قص مقطع: صف أسفل الـ DropZone بحقلي بداية ونهاية بصيغة `hh:mm:ss` مع أزرار +/- (معطّلان أثناء التحويل)، يُترجمان إلى `-ss` و`-t` قبل `-i`، والنهاية تُملأ تلقائياً بطول الفيديو عند تحميله، ولا يُحفظان في الإعدادات.
- الصفوف الخاصة بالوضع تُظهر وتُخفي بـ `IsVisible`: Format للصور وWidth (Original/Custom + px) لـ GIF.
- واجهة عربي/إنجليزي بتبديل فوري عبر استبدال قاموس الموارد و `FlowDirection` الصحيح، والافتراضي لغة النظام.
- حفظ الإعدادات وآخر فيديو مختار في `ApplicationData/VideoToImagesAndGIFApp/settings.json` (`%APPDATA%` على Windows و `~/.config` على Linux) واستعادتها تلقائياً عند فتح البرنامج.
- النشر: AppImage فقط، يُبنى على Ubuntu عبر GitHub Actions (`.github/workflows/appimage.yml`) بـ `dotnet publish -r linux-x64 --self-contained` + AppDir + AppRun + ملف `.desktop` وأيقونة PNG من `AppIcon.ico`.

## معيار الاكتمال
- `dotnet build` بدون أي warnings، و`dotnet test` ينجح بالكامل.
- ffmpeg/ffprobe يُحمَّلان تلقائياً إلى `Path.GetTempPath()` عند أول تشغيل مع عرض تقدم التحميل.
- لا منطق في Code-behind ولا تعليقات في أي ملف كود.
- الواجهة تدعم اللغتين فوراً مع FlowDirection صحيح.
- Progress و Cancel يعملان فعلياً أثناء التحويل.
