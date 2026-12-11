# KA Screen Recorder

**Dars va qo'llanma videolari uchun bepul ekran yozish dasturi (Windows).**

Dasturlar bo'yicha video dars yozayotganda bosilgan tugmalar kombinatsiyasi (`Ctrl + Shift + L` kabi) videoga avtomatik chiqadi. Kadr Bandicam'dagi kabi sichqonchaga ergashadi, sichqoncha bosilgan joy esa ajratib ko'rsatiladi. Shu sabab montajda bularni qo'lda qo'shish shart emas.

![Asosiy oyna](docs/screens/01-yozish.webp)

## Imkoniyatlar

- **4 xil rejim:** butun ekran, hudud, alohida oyna, sichqonchaga ergashish
- **Vertikal 9:16** rejim: Shorts, Reels va TikTok uchun 1080×1920 video
- **Ovoz:** mikrofon va kompyuter ovozi birga yoziladi, mikrofondagi **shovqin kamaytiriladi**
- **Hotkey overlay:** `Ctrl/Alt/Win + tugma` kombinatsiyalari video pastida chiqadi va alohida **.srt** faylga ham yoziladi. Oddiy matn, jumladan parollar, ko'rsatilmaydi
- **Sichqoncha:** bosish effekti (chap tugma sariq, o'ng tugma ko'k), kursor halqasi yoki spotlight
- **3-2-1 sanoq**, **pauza**, **marker** (xato yoki muhim joyni belgilash, keyin `_markerlar.txt` faylga yoziladi)
- **Fokus rejimi:** yozish vaqtida ish stoli ikonkalari va Windows bildirishnomalari yashiriladi
- **Profillar:** "Excel darsi", "YouTube Shorts" kabi tayyor sozlamalar to'plami
- **Fayl nomi shabloni:** `{loyiha}_{nn}_{sana}` → `Excel-darsi_07_11-12-2026.mp4`
- **Yozuvlar ro'yxati:** videoni ochish, papkada ko'rsatish, nomini o'zgartirish, o'chirish
- **Xavfsiz yozish:** tok o'chsa yoki dastur yopilib qolsa ham video saqlanib qoladi
- Videokarta bo'lsa, u avtomatik ishlatiladi (NVIDIA, Intel, AMD)
- Dastur ichidan yangilanish

| Yozuvlar | Fayl nomi | Effektlar |
|---|---|---|
| ![](docs/screens/02-yozuvlar.webp) | ![](docs/screens/03-fayl-nomi.webp) | ![](docs/screens/04-effektlar.webp) |

## O'rnatish

1. [Releases](https://github.com/wmteam95/ka-screen-recorder/releases/latest) sahifasidan `KA-Screen-Recorder-Setup-x.y.z.exe` faylini yuklab oling.
2. Faylni ishga tushiring. Windows "SmartScreen" ogohlantirishini chiqarsa, **"Подробнее" / "More info" → "Выполнить в любом случае" / "Run anyway"** tugmasini bosing. Dastur imzolanmagani uchun bu ogohlantirish chiqadi, bu normal holat.
3. Talablar: Windows 10 (2004 va undan yangi) yoki Windows 11, 64-bit.

## Standart tugmalar

| Amal | Tugma |
|---|---|
| Yozishni boshlash / to'xtatish | `Ctrl + Shift + F9` |
| Pauza / davom etish | `Ctrl + Shift + F10` |
| Marker qo'yish | `Ctrl + Shift + F8` |
| Kursor ajratishni yoqish / o'chirish | `Ctrl + Shift + H` |

Tugmalarni **Sozlamalar → Hotkey'lar** bo'limida o'zgartirish mumkin. Oddiy F8/F9/F10 tugmalari tavsiya etilmaydi, chunki Excel'da ular band.

## Ma'lumotlar qayerda saqlanadi

- Videolar: standart holatda `Videolar\KA Screen Recorder` papkasida (sozlamalarda o'zgartiriladi).
- Sozlamalar va profillar: `%LocalAppData%\KAScreenRecorder`. Dastur yangilanganda bu ma'lumotlar o'chmaydi.
- Dastur internetga faqat yangilanishni tekshirish va "Boshqa loyihalar" ro'yxatini olish uchun ulanadi.

## Rejalar

- **2-faza:** ekranga chizish, veb-kamera, teleprompter
- **3-faza:** avto-zoom (bosilgan joyga yaqinlashish)

## Texnologiyalar

C# (.NET 10, WPF + WebView2), [FFmpeg](https://ffmpeg.org) (video kodlash), [NAudio](https://github.com/naudio/NAudio) (ovoz yozish). Installer GitHub Actions'da Inno Setup yordamida yig'iladi.

## Litsenziya

[GPL-3.0](LICENSE). Dastur ichida FFmpeg'ning GPL yig'masi ishlatiladi.

---

Muallif: **Valijon Maxmudov**, [Kompyuter Akademiyasi](https://t.me/Kompyuter_Akademiyasi) · [umaxmudov.uz](https://umaxmudov.uz)
