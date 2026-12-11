// Muallif va boshqa loyihalar (umaxmudov.uz → Loyihalar bo'limi asosida).
// Internet bo'lsa, ro'yxat GitHub'dagi projects.json dan yangilanadi.
export const AUTHOR = {
  name: 'Valijon Maxmudov',
  role: "IT va texnologiya sohasida bilim va tajribamni sodda, tushunarli va amaliy misollar orqali ulashaman.",
  goal: "Maqsadim — o'zbek tilida sifatli, amaliy va bepul ta'lim resurslarini yaratish.",
  photo: 'https://umaxmudov.uz/uploads/images/1796802177770-900376/v.maxmudov.webp',
  bio: [
    "Kompyuter bilan 2015-yilda o'qishga kirganimdan boshlab tanishib boshlaganman. Litsey paytlari rus tilini yaxshi o'rganganim sababli kompyuterni o'rganish qiyin bo'lmagandi. O'qish paytlari oddiy amaliyotlarni (antivirus bazasini yangilash, Windows o'rnatish, printerlarni ulash) tanish va domlalarim uchun qayta qayta qilardim va nimadir yechim topishim kerak deb yurardim.",
    "2017-yil Yoshlar Ittifoqi ko'magida 1-2 oy kompyuter savodxonligi bo'yicha bepul, oflayn dars o'tib ham yurgandim, lekin bu yechim emasdi. Oddiy amaliyotlar uchun odamlar vaqt va pul sarflashi noto'g'ri deb o'ylab yurardim.",
    "2020-yil karantin sababli hamma uyda o'tirishga majbur bo'lishdi va shunda videodarslar yozib institutdagi ustoz va kursdoshlarga tashlab qo'yaman deb kanal ochdim (Kompyuter Akademiyasini). Allohning marhamati bilan mehnatimiz ko'pchilikka yoqib, loyihalarimiz ommalashib ketdi.",
    "Bugun bor e'tiborimni ta'lim bo'yicha loyihalarni yuritishga qaratganman: videodarslar, Telegram botlar, saytlar KA Klaviatura va KA Screen Recorder kabi bepul dasturlar.",
  ],
  skills: ['Kompyuter savodxonligi', 'Word / Excel / PowerPoint', 'Google Docs / Sheets / Slides', 'AutoCAD', 'SQL', 'Python', 'Video montaj'],
  links: [
    { label: 'umaxmudov.uz', url: 'https://umaxmudov.uz/about' },
    { label: 'Telegram', url: 'https://t.me/wmteam95' },
    { label: 'YouTube', url: 'https://www.youtube.com/@kompyuter_akademiyasi' },
    { label: 'LinkedIn', url: 'https://www.linkedin.com/in/valijon-makhmudov' },
    { label: 'GitHub', url: 'https://github.com/wmteam95' },
  ],
};

const tg = (u) => ({ label: 'Telegram', url: u });
const yt = (u) => ({ label: 'YouTube', url: u });
const site = (u) => ({ label: 'Sayt', url: u });
const gh = (r) => ({ label: 'GitHub', url: 'https://github.com/wmteam95/' + r });

export const PROJECTS = {
  channels: [
    { abbr: 'KA', title: 'Kompyuter Akademiyasi', desc: "Kompyuter savodxonligini oshirishga yo'naltirilgan asosiy loyiha", color: '#3E5BD8', links: [tg('https://t.me/Kompyuter_Akademiyasi'), yt('https://www.youtube.com/channel/UC_9lnaTDpVTRtqDblskeUbA')] },
    { abbr: 'DM', title: 'Data Maxmudov', desc: "Data bilan bog'liq kasblarni birgalikda o'rganamiz", color: '#7C3AED', links: [tg('https://t.me/data_maxmudov'), yt('https://www.youtube.com/@data_Maxmudov')] },
    { abbr: 'MM', title: 'Muhandislar Maktabi', desc: "Muhandislik kasblariga oid ko'nikmalar", color: '#0369A1', links: [yt('https://youtube.com/channel/UC5hqh0PCO4cmHNjXy1ATmJA')] },
    { abbr: 'MT', title: 'Maxmudovning Tajribasi', desc: 'Ish va o\'qish davomida orttirilgan tajribalar blogi', color: '#475569', links: [tg('https://t.me/Maxmudovning_tajribasi')] },
    { abbr: 'OB', title: 'OfisDarsBot', desc: "Ofis xodimlari uchun videodarslar, dastur va qo'llanmalar", color: '#B45309', links: [tg('https://t.me/OfisDarsBot')] },
    { abbr: 'EB', title: 'ExcelDarsBot', desc: "Excel'ni o'rganish uchun barcha ma'lumotlar", color: '#15803D', links: [tg('https://t.me/ExcelDarsBot')] },
    { abbr: 'IB', title: 'UzIELTSbot', desc: 'IELTS sertifikatiga tayyorlanuvchilar uchun', color: '#BE185D', links: [tg('https://t.me/UzIELTSbot')] },
    { abbr: 'AC', title: 'UzAutoCADbot', desc: "AutoCAD'ni mustaqil o'rganish uchun", color: '#B91C1C', links: [tg('https://t.me/uzautocadbot')] },
  ],
  sites: [
    { abbr: 'uM', title: 'umaxmudov.uz', desc: "Muallifning shaxsiy sayti: kurslar, maqolalar va loyihalar", color: '#374151', links: [site('https://umaxmudov.uz')] },
    { abbr: 'KS', title: 'Kompyuter Savodxonligi kursi', desc: 'Amaliy videodarslar asosidagi tizimli kurs', color: '#2563EB', links: [site('https://www.kompyuter-savodxonligi.uz/'), tg('https://t.me/ks_kursi')] },
    { abbr: 'SA', title: 'SunAI.uz', desc: 'Quyosh stansiyalari samaradorligini hududlar bo\'yicha hisoblash', color: '#CA8A04', links: [site('https://sunai.uz/')] },
  ],
  apps: [
    { abbr: 'VM', title: 'Barcha dasturlar', desc: "Valijon Maxmudovning barcha Windows va Android dasturlari", color: '#0B0D12', links: [{ label: 'Sahifa', url: 'https://wmteam95.github.io' }] },
    { abbr: 'KA', title: 'KA Klaviatura', desc: "O'zbekcha tez yozish trenajori · Windows", color: '#3E5BD8', links: [gh('ka-klaviatura')] },
    { abbr: 'SR', title: 'KA Screen Recorder', desc: "Dars videolari uchun ekran yozish dasturi · Windows", color: '#E5484D', links: [gh('ka-screen-recorder')] },
    { abbr: 'DM', title: 'DM SQL', desc: 'SQL kursi va ichki SQL Server muhiti · Windows', color: '#0F766E', links: [gh('data-maxmudov-sql')] },
    { abbr: 'SI', title: 'Solar Installer', desc: "QFES o'rnatuvchilar uchun kalkulyator va qo'llanma · Android", color: '#CA8A04', links: [gh('solar-installer-releases')] },
    { abbr: 'PO', title: 'Pro OS', desc: "Odatlar, rejalar, xarajatlar va kitoblar uchun · Android", color: '#111827', links: [gh('pro-os')] },
    { abbr: 'KS', title: 'KS Students', desc: "Kurs o'quvchilari va to'lovlarni yuritish · Android", color: '#0891B2', links: [gh('kurs-oquvchilar')] },
  ],
};
