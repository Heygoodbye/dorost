<p align="center"><img src="assets/logo.png" width="112" alt="درست‌نویس"></p>

# درست‌نویس (Dorost)

هر جای ویندوز که می‌نویسی، با یه میانبر همون‌جا درستش می‌کنه. کاملاً آفلاین.

*Offline spelling, grammar, keyboard-layout and Finglish fixer for Windows. Select text in any app, double-tap right Shift, done. English and Persian.*

<p align="center"><img src="assets/shots/popup.png" width="420" alt="پاپ‌آپ اصلاح‌ها با دلیل"> <img src="assets/shots/window1.png" width="420" alt="پنجره‌ی برنامه"></p>

| کار | چطور |
|---|---|
| درست کردن متن انتخاب‌شده | دو بار `Shift` راست |
| درست کردن خط فعلی | بدون انتخاب متن، دو بار `Shift` راست |
| برگردوندن همه | دکمه‌ی «برگردون» توی پاپ‌آپ یا `Ctrl+Z` |
| برگردوندن یکی (و یاد گرفتنش) | فلش کنار همون مورد |
| تنظیمات | کلیک روی آیکون کنار ساعت |

## چی رو درست می‌کنه
- غلط املایی انگلیسی و فارسی، با توجه به کلمه‌های کنارش
- گرامر انگلیسی با دلیل هر اصلاح: زمان فعل، جمع و مفرد، a و an، حرف اضافه، ترتیب سؤال و مقایسه
- کیبورد اشتباه: `sghl` به «سلام» و `اثممخ` به `Hello`
- فینگلیش: `salm chtri` به `salam chetori`؛ تبدیل به فارسی (`chetori` به «چطوری») یه گزینه‌ی خاموش توی تنظیماته
- نیم‌فاصله، «ي/ك» عربی و نقطه‌گذاری

به لینک، ایمیل، مسیر فایل، کد و دستورهای ترمینال دست نمی‌زنه.

## محدودیت‌ها
- توی ترمینال‌ها عمداً کار نمی‌کنه.
- توی پنجره‌هایی که با دسترسی Administrator باز شدن، ویندوز اجازه نمی‌ده.
- متن با قالب ساده جایگزین می‌شه؛ بولد یا لینکِ وسط متن انتخاب‌شده از بین می‌ره.

- گرامر با قاعده کار می‌کنه: غلط‌های رایج رو می‌گیره، ولی جمله‌های خیلی پیچیده و لحن نوشته رو نه.

## نصب
1. [فایل zip رو از Releases بگیر](https://github.com/Heygoodbye/dorost/releases/latest) و از حالت فشرده دربیار.
2. روی `install.cmd` دوبار کلیک کن. برای کاربر فعلی نصب می‌شه و با ویندوز بالا میاد.

ویندوز ۱۰ یا ۱۱ (۶۴ بیتی) و [‎.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) لازمه. برنامه امضای دیجیتال نداره، پس ممکنه ویندوز بار اول هشدار بده.

## ساخت از روی کد
‏‎.NET 8 SDK لازمه.
```powershell
git clone https://github.com/Heygoodbye/dorost
cd dorost
dotnet publish src -c Release -o app
powershell -ExecutionPolicy Bypass -File .\install.ps1
```
حذف: همون دستور آخر با `-Uninstall`.

## تست
```powershell
dotnet run --project tests -c Release -- cases tests/cases.txt
dotnet run --project tests -c Release -- cases tests/grammar.txt
dotnet run --project tests -c Release -- same tests/correct.txt
```

## ساخت دوباره‌ی دیتابیس
```powershell
python -I data-src/build.py <پوشه‌ی فهرست‌ها> src/words.bin
python -I data-src/forms.py <پوشه‌ی فهرست‌ها> src/forms.tsv
```

## منابع و مجوزها
فهرست کلمه‌ها از SymSpell، Hunspell (SCOWL)، Lilak و FrequencyWords میاد و فونت، وزیرمتنه. جزئیات و متن مجوزها: [`licenses`](licenses/README.md).
