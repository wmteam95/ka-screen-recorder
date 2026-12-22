// Muallif va boshqa loyihalar (umaxmudov.uz → Loyihalar bo'limi asosida).
// Quyidagi ro'yxat — internet bo'lmagandagi zaxira; aslida umaxmudov.uz/loyihalar dan olinadi.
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
    { abbr: 'VP', title: 'vProjects.uz', desc: "Muallifning barcha loyihalarini nazorat qilish platformasi", color: '#4F46E5', links: [site('https://vprojects.uz/')] },
  ],
  apps: [
    { abbr: 'KA', title: 'KA Klaviatura', desc: "O'zbekcha tez yozish trenajori · Windows", color: '#3E5BD8', links: [gh('ka-klaviatura')] },
    { abbr: 'SR', title: 'KA Screen Recorder', desc: "Dars videolari uchun ekran yozish dasturi · Windows", color: '#E5484D', links: [gh('ka-screen-recorder')] },
    { abbr: 'DM', title: 'DM SQL', desc: 'SQL kursi va ichki SQL Server muhiti · Windows', color: '#0F766E', links: [gh('data-maxmudov-sql')] },
    { abbr: 'KO', title: "KA Ko'zni asra", desc: 'Tanaffus eslatgichi · Windows', color: '#1F8A70', links: [gh('ks-kozni-asra')] },
    { abbr: 'SI', title: 'Solar Installer', desc: "QFES o'rnatuvchilar uchun kalkulyator va qo'llanma · Android", color: '#CA8A04', links: [gh('solar-installer-releases')] },
    { abbr: 'PO', title: 'Pro OS', desc: "Odatlar, rejalar, xarajatlar va kitoblar uchun · Android", color: '#111827', links: [gh('pro-os')] },
    { abbr: 'KS', title: 'KS Students', desc: "Kurs o'quvchilari va to'lovlarni yuritish · Android", color: '#0891B2', links: [gh('kurs-oquvchilar')] },
  ],
};

// ---------------- umaxmudov.uz/loyihalar ----------------
// Yagona manba: saytga loyiha qo'shilsa, dasturda o'zi chiqadi. Oxirgi nusxa keshda turadi.
export const LOYIHALAR = 'https://umaxmudov.uz/loyihalar';
const CATEGORY = { 1: 'sites', 2: 'apps', 3: 'apps', 4: 'channels', 5: 'channels', 6: 'channels' };
const norm = (u) => String(u).toLowerCase().replace(/^https?:\/\/(www\.)?/, '').replace(/\/+$/, '');
const linkLabel = (u) => (/\/\/(www\.)?t\.me\//.test(u) ? 'Telegram' : /youtu/.test(u) ? 'YouTube' : /github\.com/.test(u) ? 'GitHub' : 'Sayt');
const guess = (u) => (/github\.com/.test(u) ? 'apps' : /t\.me\/|youtu/.test(u) ? 'channels' : 'sites');
const firstSentence = (s) => (String(s || '').match(/^.*?[.!?](?=\s|$)/s) || [String(s || '')])[0].replace(/\.$/, '');

export function portfolioToGroups(list) {
  if (!Array.isArray(list)) return null;
  const known = new Map(); // tanish loyihalarning belgisi va rangi
  for (const p of [...PROJECTS.channels, ...PROJECTS.sites, ...PROJECTS.apps]) for (const l of p.links) known.set(norm(l.url), p);
  const g = { channels: [], sites: [], apps: [] };
  for (const p of list) {
    const urls = (p && Array.isArray(p.links) ? p.links : []).map((l) => (typeof l === 'string' ? l : l && l.url)).filter((u) => /^https?:\/\//.test(u || ''));
    if (!p || !p.title || p.isVisible === false || !urls.length) continue;
    const k = known.get(norm(urls[0])) || {};
    const sold = p.status === 'sold' ? p.statusNote || 'Sotilgan' : '';
    g[CATEGORY[p.categoryId] || guess(urls[0])].push({
      title: p.title,
      desc: [firstSentence(p.description), sold].filter(Boolean).join(' · '),
      abbr: k.abbr || p.title.slice(0, 2).toUpperCase(),
      color: k.color || '#475569',
      links: urls.map((url) => ({ label: linkLabel(url), url })),
    });
  }
  return g.channels.length + g.sites.length + g.apps.length ? g : null;
}
