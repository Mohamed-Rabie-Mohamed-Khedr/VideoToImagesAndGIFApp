# AGENTS.md

## نظرة عامة
تطبيق WPF يحوّل فيديو إلى (أ) صور في مجلد جديد أو (ب) GIF، عبر FFmpeg. المعالجة streaming بالكامل بدون تحميل الفريمات في الذاكرة. ثلاثة مشاريع: واجهة فقط في `VideoToImagesAndGIFApp` وكل المنطق (Models / Services / ViewModels) في DLL مستقل `VideoToImagesAndGIFApp.Core`، والاتجاه: `View ← ViewModel ← Services ← Models`.

## التقنيات
- .NET 10 و C# 14: Nullable، file-scoped namespaces، records للـ Models، async/await مع CancellationToken.
- MVVM عبر CommunityToolkit.Mvvm فقط (ObservableProperty / RelayCommand)، بدون DI container.
- `ffmpeg.exe` و `ffprobe.exe` يُبحث عنهما في `Path.GetTempPath()` ويُحمَّلان من الإنترنت عند أول تشغيل إن لم يكونا موجودين، والاستدعاء مباشرة عبر `Process` بدون مكتبات وسيطة.
- Fluent theme المدمج `ThemeMode="System"` مع Light/Dark تلقائي (تحذير WPF0001 مُعطّل في csproj).

## هيكل المجلدات
```
VideoToImagesAndGIFApp/
├── AGENTS.md
├── VideoToImagesAndGIFApp.slnx
├── VideoToImagesAndGIFApp/          واجهة WPF فقط
│   ├── VideoToImagesAndGIFApp.csproj
│   ├── App.xaml / App.xaml.cs
│   ├── Views/         MainWindow.xaml و DropZone.cs
│   └── Resources/     Strings.ar.xaml و Strings.en.xaml و Theme.xaml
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
- بدون منطق في Code-behind (يُسمح فقط بـ boilerplate `InitializeComponent`).
- لا تحميل فريمات في الذاكرة، وكل المعالجة streaming عبر FFmpeg.
- ألوان وتباعد ثابتة من `Theme.xaml`.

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
- Progress bar حقيقي من `-progress pipe:1`، وزر Cancel، وزر فتح المجلد أو الملف بعد الانتهاء، ويفتح المجلد تلقائياً عند نجاح التحويل.
- قص مقطع: صف «المقطع» أسفل معلومات الفيديو بحقلي بداية ونهاية بصيغة `hh:mm:ss` مع أزرار +/-، يُترجمان إلى `-ss` و`-t` قبل `-i`، والنهاية تُملأ تلقائياً بطول الفيديو عند تحميله، ولا يُحفظان في الإعدادات.
- واجهة عربي/إنجليزي بتبديل فوري عبر Resource Dictionaries مع FlowDirection صحيح، والافتراضي لغة النظام.
- حفظ الإعدادات وآخر فيديو مختار في `%APPDATA%\VideoToImagesAndGIFApp\settings.json` واستعادتها تلقائياً عند فتح البرنامج.

## معيار الاكتمال
- `dotnet build` بدون أي warnings، و`dotnet test` ينجح بالكامل.
- ffmpeg/ffprobe يُحمَّلان تلقائياً إلى `Path.GetTempPath()` عند أول تشغيل مع عرض تقدم التحميل.
- لا منطق في Code-behind ولا تعليقات في أي ملف كود.
- الواجهة تدعم اللغتين فوراً مع FlowDirection صحيح.
- Progress و Cancel يعملان فعلياً أثناء التحويل.
