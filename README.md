# Video to Images & GIF

تطبيق سطح مكتب بـ Avalonia يحوّل فيديو إلى صور في مجلد جديد أو إلى GIF عبر FFmpeg، يعمل على Windows و Linux من كود واحد.

## المزايا
- اختيار الفيديو عبر Browse أو Drag & Drop مع عرض المدة والأبعاد وFPS.
- وضعان: صور (PNG / JPG / WEBP) أو GIF بعرض مخصص أو أصلي.
- التحكم بعدد الفريمات: FPS ثابت أو عدد صور كلي.
- قص مقطع ببداية ونهاية `hh:mm:ss`، شريط تقدم حقيقي، وإمكانية الإلغاء.
- واجهة عربي/إنجليزي بتبديل فوري مع دعم RTL.
- حفظ الإعدادات تلقائياً واستعادتها عند الفتح.
- لا يحتاج تثبيت FFmpeg: يُبحث في PATH ثم يُحمَّل تلقائياً عند أول تشغيل.

## البناء والتشغيل
```bash
dotnet build VideoToImagesAndGIFApp.slnx
dotnet run --project VideoToImagesAndGIFApp
dotnet test
```

## الهيكل
- `VideoToImagesAndGIFApp` — واجهة Avalonia (Views + Resources).
- `VideoToImagesAndGIFApp.Core` — المنطق: Models و Services و ViewModels.
- `VideoToImagesAndGIFApp.Tests` — اختبارات ArgsBuilder.

## النشر
AppImage يُبنى تلقائياً على Ubuntu عبر GitHub Actions عند الرفع إلى `main` (`.github/workflows/appimage.yml`).
