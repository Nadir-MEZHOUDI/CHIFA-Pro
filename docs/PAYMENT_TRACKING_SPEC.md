# مواصفات تتبع دفع البوردورو والفواتير

**النسخة:** 1.0 — 2026-11-28
**الحالة:** مسودة للموافقة قبل التنفيذ
**المرجع:** `H:\GestionPharm\CHIFA Mobile\Chifa Mobile Serveur\PLAN-IMPLEMENTATION-STATUT-FACTURES-AR.md` (مُكيَّف مع بنية SmartCHIFA وقراراتنا)

---

## 0. الهدف

أن يعرف الصيدلي، لكل bordereau ولكل وصفة (فاتورة):

- ما الذي دُفع **كاملاً**،
- ما الذي دُفع **ناقصاً** وكم الفرق،
- ما الذي **لم يُدفع** (مرفوض أو ما زال في الانتظار)،
- وكم بقي له عند CNAS/CASNOS إجمالاً (**Solde**).

اليوم SmartCHIFA يعرف فقط مجموع التحويل لكل bordereau (`bordereau.mont_vir`)، الذي يكتبه CHIFA نفسه عندما يضغط الصيدلي «Suivi» في CHIFA. لا يعرف أي فاتورة دُفعت.

---

## 1. القرارات المتفق عليها

| # | الموضوع | القرار |
|---|---|---|
| D1 | مصدر بيانات الفواتير (CNAS) | خدمة CNAS التي يستعملها CHIFA officine نفسه: `etatBordPS` و`journal_Paiement`، بنفس طريقة المصادقة. |
| D2 | CASNOS | مشمولة. الصيدلي يُدخل حسابه في خدمات CASNOS الإلكترونية مرة واحدة؛ يُحفظ مشفّراً. |
| D3 | من يجلب | `CHIFA.Agent` على الجهاز الرئيسي فقط (الخدمة أو SmartCHIFA حين يستضيف الـagent). |
| D4 | متى | يومياً تلقائياً + عند الطلب (فتح bordereau / زر «Actualiser»). |
| D5 | التخزين | `smartchifa.db` عبر `AgentDbContext` + migration EF Core. **لا كتابة أبداً في PostgreSQL الخاص بـCHIFA.** |
| D6 | إلغاء يدوي | إلغاء/استرجاع فاتورة داخل SmartCHIFA مع سجل (من، متى، لماذا). |
| D7 | الواجهات | سطح المكتب + الهاتف. |
| D8 | شاشة الـbordereaux | Solde في الأعلى + مراحل الـbordereau بتواريخها + فلتر حسب المرحلة. بدون تصدير Excel الآن. |
| D9 | فواتير الكشف غير الموجودة في الـbordereau | قسم منفصل «Autres factures»، خارج المجاميع. |
| D10 | هامش التقريب | 1 دج (`PaiementCalculator.Tolerance`). |
| D11 | الإشعارات | «Bordereau payé» و«Rejets détectés». لا إشعار «غير مدفوع منذ مدة». |

---

## 2. ⚠️ نقاط تحتاج موافقتك قبل الكود

| # | النقطة | الاقتراح |
|---|---|---|
| B1 | ✅ **موافق (2026-11-28).** Nadir أكّد أن طريقة الاتصال الموثّقة في `D:\Projects\Decompiled\CHIFA_OFFICINE_3.0.4.3\CNAS_WEB_SERVICES.md` هي المسموح بها من CNAS. المفتاح اليومي `calculCle` (أول 8 أرقام من `code_ps` + تاريخ اليوم) وترويسة خام `Authorization: <code_ps>:<cle>`. | يُحسب المفتاح بتاريخ الجزائر (`Africa/Algiers`) وليس بساعة الجهاز فقط؛ عند 401/403 نعيد المحاولة مرة بتاريخ الأمس/الغد قبل إعلان الفشل. |
| B2 | شهادة HTTPS: CHIFA يقبل **أي** شهادة لأن الخدمة على عنوان IP مباشر (`41.111.149.250`). | TLS 1.2. قبول شهادة غير صالحة **فقط** لهذين المضيفين (`41.111.149.250` و`elhanaa.cnas.dz`)، وليس لأي اتصال آخر في التطبيق. نجرّب الـIP أولاً (كما CHIFA) ثم `elhanaa.cnas.dz`. لا نعيد فرع شبكة `10.236.*` المعطوب. |
| B3 | ✅ **حُسم جزئياً** بـ`H:\GestionPharm\CHIFA Mobile\Chifa Mobile Serveur\PLAN-INTEGRATION-CASNOS-AR.md`: الدخول OAuth password grant (`POST /oauth/token`) بحساب dhamancom للصيدلية. **الكشف لا يحتوي رقم الفاتورة** → المطابقة بالمؤمَّن (`no_assure` + `rang_ad`) والمبلغ، وتُعرض «non confirmée». | يبقى التحقق اليدوي (M0 في تلك الخطة) بحساب صيدلية حقيقي قبل تفعيل CASNOS. CASNOS في المرحلة 3، خلف إعداد «Activer CASNOS». |
| B4 | الأجهزة الثانوية لا تفتح `smartchifa.db`. | على الأجهزة الثانوية نعرض الحالة على مستوى الـbordereau فقط (كما اليوم) مع نص «Détail par facture disponible sur le poste principal». (يمكن لاحقاً جعلها تسأل الـagent عبر الـgateway.) |

---

## 3. مصادر البيانات

### 3.1 CHIFA PostgreSQL (قراءة فقط، موجود)

| الحقل | الاستعمال |
|---|---|
| `bordereau.num_bord`, `code_centre`, `etat` (`O`/`C`) | قائمة الـbordereaux ومرحلتا «Ouvert/Clôturé» |
| `date_cloture`, `date_depot_ftp` | مرحلتا «Clôturé» و«Déposé» |
| `mont_vir` | احتياط: إن لم يتوفر كشف CNAS نستعمل المبلغ الذي سجّله CHIFA |
| فواتير الـbordereau (`FactureDto`: `NumFact`, `MontOff`, `Majoration`, `NumAssure`, `Rang`, `Malade`) | المبلغ المستحق لكل فاتورة |
| `code_ps` (جدول الصيدلية/الإعدادات) | هوية الصيدلية عند CNAS |

### 3.2 CNAS — حالة الـbordereau

```
GET {ws_url_suivi_bord}/etatBordPS/{code_ps}/{num_bord}
Authorization: {code_ps}:{cle}          (ليست Basic ولا Base64)
```

الرد نص مفصول بـ`;`. **تم التحقق على 20 bordereau حقيقياً (2026-11-28)**؛ الأسماء هنا أدق من تسميات CHIFA:

| الفهرس | المعنى الفعلي | يطابق في الكشف | تسمية CHIFA |
|---|---|---|---|
| `[0]` | تاريخ التحميل عند CNAS | `date_chargement` | — |
| `[1]` | تاريخ الاستلام | `date_reception` | «Liquidé» |
| `[2]` | تاريخ إصدار كشف الدفع | `date_paiement` | «Validé» |
| `[3]` | تاريخ التحويل البنكي | — | «Payé» |
| `[4]` | المبلغ المحوَّل (= ما يكتبه CHIFA في `mont_vir`) | — | — |

القيم الفارغة تأتي كنص `null`. مثال bordereau لم يُدفع: `25/11/2026;null;null;null;0`.
رد فارغ أو خطأ = «Non disponible»، وليس «غير مدفوع».

### 3.3 CNAS — كشف الدفع

```
GET {ws_url_suivi_bord}/journal_Paiement/{code_ps}/{num_bord}/{centre}
```

JSON. **ما يرجعه الخادم فعلاً** (أقل مما في فئة CHIFA):

- الرأس: `officine`, `centre_ps`, `num_bord`, `etat`, `date_chargement`، ثم `date_reception` و`date_paiement` عندما يوجدان. **لا مبالغ في الرأس** (`nb_fact`, `mont_*` غير موجودة).
- `etat`: `L` = لم يصدر كشف الدفع بعد (`detail_journal` فارغ)؛ `P` = كشف الدفع صادر (فيه السطور).
- `detail_journal[]`: `num_assure`, `nom`, `prenom`, `num_fact`, `date_fact` (`dd/MM/yyyy`)، `mont_ps`, `mont_maj`, `mont_as`, `mont_mut`. **كلها نصوص** (`"77.6"`) → `InvariantCulture`.
- `mont_ps = mont_as + mont_mut` (المبلغ الكامل للصيدلية).
- `centre` في المسار = `bordereau.code_centre` الرقمي (مثلاً `11405`، `91405` لـHORS CNAS)، وليس اسم المركز.

**ملاحظة مهمة:** يمكن أن يكون `etat = P` بالسطور بينما `etatBordPS` ما زال `null` في التواريخ (مثال `024426`): كشف الدفع صادر والتحويل لم يصل. هذه هي مرحلة «En paiement».

URL الأساسي: `ws_url_suivi_bord` و`ws_url_suivi_bord2` (ثوابت داخل CHIFA، وليست في القاعدة). نضعهما في `appsettings.json` للـagent.

### 3.4 CASNOS

التفاصيل الكاملة في `PLAN-INTEGRATION-CASNOS-AR.md`. الخلاصة:

```
POST https://services.casnos.dz/oauth/token
     username=<num_pharm>&password=<mdp>&grant_type=password   → access_token, expires_in (≈3600)
GET  /api/officine/{num_pharm}/date_integration/A/{page}/50                (≤ 40 صفحة، يتوقف عند totalCount)
GET  /api/decompte/{num_pharm}/{num_brd}/date_verif/A/1/10000
Authorization: Bearer <token>
```

- `num_pharm` = اسم مستخدم CASNOS (dhamancom)، **ليس** `code_ps` من CHIFA.
- القائمة: `num_brd`, `etat_brd` (`P`/`V`/`L`)، `datE_MISE_PAIEMENT` (اقرأ أيضاً `date_mise_paiement`)، `nbrE_FACT`, `date_cloture`, `date_Depot`.
- الـdécompte: `num_dec`, `no_assure`, `matricule`, `rang_ad`, `mnttotal`, `etat`, `date_verif`, `datE_MISE_PAIEMENT`. **لا `num_fact`.**
- التواريخ: `dd/MM/yyyy`، `yyyy-MM-dd`، `dd/MM/yyyy HH:mm:ss`.
- الـtoken يُجدَّد قبل 5 دقائق من انتهائه؛ 401 → login واحد ثم فشل واضح (لا حلقة)؛ 429/5xx → backoff.
- مراكز CASNOS: كود يبدأ بـ`2` (CASNOS) أو `8` (H.C CASNOS). لا نطلب بوردوروات CNAS من CASNOS.
- TLS: شهادة `services.casnos.dz` تُتحقق بشكل عادي (لا استثناء).

**المطابقة في CASNOS:** نجمع سطور الكشف حسب (`no_assure`, `rang_ad`) ونقارنها بمجموع فواتير نفس المؤمَّن في الـbordereau. فاتورة مؤمَّن غائب = Rejetée؛ فرق ≥ 1 دج = Payée partiellement؛ سطر بلا فاتورة = Autres factures. FAE في CASNOS **غير مؤكد**: نحسبه بالطريقتين على أول bordereau حقيقي ونثبّت القاعدة. كل حالات CASNOS تُعرض بعلامة «par assuré» لأن المطابقة ليست فاتورة بفاتورة.

---

## 4. نموذج البيانات (SQLite — `CHIFA.Agent.Data`)

migration جديدة `AddPaymentTracking`. أسماء snake_case تلقائياً.

```csharp
/// حالة الدفع لكل bordereau كما جاءت من CNAS/CASNOS.
public class PaiementBordereau
{
    public required string NumBord { get; set; }        // PK (مع Source)
    public required string Source { get; set; }         // "CNAS" | "CASNOS"
    public string? Centre { get; set; }
    public DateTime? DateLiquidation { get; set; }
    public DateTime? DateValidation { get; set; }
    public DateTime? DateVirement { get; set; }
    public decimal MontantVire { get; set; }
    public int? NbFacturesJournal { get; set; }          // null = لا كشف بعد
    public decimal? MontantJournal { get; set; }         // mont_total_ps
    public bool Definitif { get; set; }                  // مدفوع + كشف محمّل → لا يُعاد جلبه يومياً
    public DateTime FetchedAt { get; set; }
}

/// سطر من كشف الدفع (فاتورة دفعتها CNAS/CASNOS).
public class LigneJournal
{
    public required string NumBord { get; set; }        // PK (NumBord, NumFact)
    public required string NumFact { get; set; }        // كما جاء، بدون تطبيع
    public string? NumAssure { get; set; }
    public DateTime? DateFact { get; set; }
    public decimal MontPs { get; set; }
    public decimal MontMaj { get; set; }
    public decimal MontAs { get; set; }
    public decimal MontMut { get; set; }
}

/// سجل كل محاولة جلب (للتشخيص). بدون أسماء مرضى.
public class JournalFetchLog
{
    public long Id { get; set; }
    public required string NumBord { get; set; }
    public required string Source { get; set; }
    public required string Endpoint { get; set; }        // "etatBordPS" | "journal_Paiement" | "casnos/decompte"
    public DateTime FetchedAt { get; set; }
    public int? HttpStatus { get; set; }
    public int? RowCount { get; set; }
    public string? Error { get; set; }                   // ≤ 500 حرف
}

/// الإلغاء اليدوي الحالي لكل فاتورة.
public class AnnulationFacture
{
    public required string NumFact { get; set; }        // PK
    public required string NumBord { get; set; }
    public bool Annulee { get; set; }
    public string? Motif { get; set; }
    public required string Par { get; set; }            // "Poste PHARMA-01" أو "Téléphone de Karim"
    public DateTime Le { get; set; }
}

/// كل تغيير إلغاء/استرجاع (لا يُحذف أبداً).
public class AnnulationHistorique
{
    public long Id { get; set; }
    public required string NumFact { get; set; }
    public bool Annulee { get; set; }
    public string? Motif { get; set; }
    public required string Par { get; set; }
    public DateTime Le { get; set; }
}
```

- **لا نخزّن `nom`/`prenom`** من الكشف: الاسم يُقرأ من CHIFA عند العرض عبر `NumAssure`. هذا يحمي بيانات المرضى ويكفي لـ«Autres factures».
- حساب CASNOS في جدول `Setting` (`casnos.account`)، مشفّراً بـDPAPI بنطاق `LocalMachine` (لأن الخدمة تعمل بحساب System وSmartCHIFA بحساب المستخدم). الـtoken نفسه في الذاكرة فقط.
- الاحتفاظ: سطور الكشف لآخر 24 شهراً؛ سجل الجلب لآخر 90 يوماً.

---

## 5. قواعد الحساب

### 5.1 المبالغ

```
مستحق(فاتورة)   = facture.mont_off + facture.mont_maj + facture.mont_maj_fae     (mont_maj_fae = 5)
مدفوع(سطر)      = mont_ps + mont_maj + (5 إن كان mont_ps + mont_maj > 0)
فرق             = مستحق − مدفوع
```

**تم التحقق (2026-11-28)** على `023626`, `023526`, `022626`, `023926`:
- فاتورة مدفوعة كاملة: `mont_ps + mont_maj` = `mont_off + mont_maj` في CHIFA بالضبط (146/148، 151/151، 198/203، 160/162).
- `mont_vir` = `Σ(mont_ps + mont_maj) + 5 × عدد السطور` بالضبط في 3 من 4؛ في `023926` الفرق 5 دج، والأرجح سطر بمبلغ 0 لا يُدفع عنه FAE — ومن هنا شرط «> 0» أعلاه (يُتحقق منه في التنفيذ).
- أمثلة الوثيقة الأصلية كانت خاطئة جزئياً: `023926` فيه **دفع جزئي لفاتورتين** (كل الفواتير موجودة)، و`022626` فيه **5 فواتير غائبة** (17 800,49 دج).

### 5.2 مطابقة الأرقام

- المفتاح: رقم الفاتورة فقط (لا مطابقة بالمبلغ).
- التطبيع للمقارنة: `Trim()` + حذف الأصفار البادئة. النص الأصلي يُحفظ للعرض.
- رقم مكرر في الكشف: نجمع السطور ونسجّل تحذيراً في `JournalFetchLog`.

### 5.3 حالة الفاتورة (`StatutFacture`)

بالترتيب، أول قاعدة تنطبق تفوز:

| # | الشرط | الحالة | اللون |
|---|---|---|---|
| 1 | ألغاها الصيدلي (`AnnulationFacture.Annulee`) | **Annulée** | رمادي |
| 2 | الـbordereau مفتوح | **En cours** | — |
| 3 | الـbordereau ليس «Payé» بعد | **En attente** | برتقالي فاتح |
| 4 | «Payé» لكن لا كشف (فشل جلب / CASNOS بلا تفاصيل / B1 مرفوض) | **Non disponible** | رمادي |
| 5 | «Payé» + كشف موجود + الفاتورة غائبة منه | **Rejetée** | أحمر |
| 6 | موجودة و`فرق ≥ 1 دج` | **Payée partiellement** (مع الفرق) | برتقالي |
| 7 | موجودة و`فرق < 1 دج` | **Payée** | أخضر |

قاعدة ثابتة: **لا تظهر «Payée» إلا إذا وُجد سطر في الكشف.**

### 5.4 مرحلة الـbordereau (`EtapeBordereau`)

أعلى مرحلة لها تاريخ:

`Ouvert → Clôturé → Déposé → Reçu CNAS → En paiement → Payé`

| المرحلة | المصدر |
|---|---|
| Ouvert / Clôturé / Déposé | CHIFA: `etat`, `date_cloture`, `date_depot_ftp` (التواريخ قبل 2000 = لا تاريخ، `PaiementCalculator.DateValide`) |
| Reçu CNAS | `etatBordPS[0..1]` (تحميل/استلام)، الكشف `etat = L` |
| En paiement | كشف الدفع صادر: `etat = P` أو `etatBordPS[2]` (date_paiement)، ولا تحويل بعد |
| Payé | `etatBordPS[3]` (تاريخ التحويل) **أو** `[4] > 0` |

- بدون اتصال بـCNAS: نستعمل `mont_vir > 0` → «Payé» (كما اليوم).
- فلتر الشاشة يتبع هذه المراحل (بدل Liquidé/Validé في المسودة الأولى، لأن CNAS لا ترجعهما بهذا المعنى).

### 5.5 نتيجة الـbordereau (`ResultatPaiement`)

حالة الـbordereau محوران فقط، في كل الشاشات (الهاتف، سطح المكتب، الإشعارات): **المرحلة** (§5.4) و**النتيجة**. النتيجة خاصية محسوبة `SuiviBordereau.Resultat` في `CHIFA.Contract`، والتسميات والألوان (`Ton`) كلها في `Libelles`؛ لا شاشة تحسب حالة بنفسها.

النتيجة `null` قبل «En paiement»، ثم:

| الشرط | النتيجة | ما يُعرض |
|---|---|---|
| فاتورة Rejetée أو Payée partiellement، أو تحويل أقل من المستحق | `AvecRejets` | «2 rejetées · 1 payée en partie»، أو «Écart de paiement» إن لم تُعرف الفواتير |
| الكشف معروف بلا رفض، أو تحويل يغطي المستحق | `SansRejet` | «Sans rejet» |
| مرحلة الدفع بلا كشف مقروء | `NonDetaille` | «Détail indisponible» |

- CASNOS: `Suivi = false` → شارة «Paiement non suivi» بدل النتيجة.
- `Libelles.Chronologie`: مرحلة تمّت دون تاريخ (إغلاق CHIFA دائماً 1900، أو `date_paiement` الغائبة عند CNAS) تُعرض «✓»، والتي لم تحدث «—».
- «Dû» واحد في كل مكان: `MontantDu` فاتورةً فاتورة دون الملغاة، ومعه تفصيله `MontantsDus` (part caisse، majorations، FAE، part assurés) من نفس الصفوف.

- لكل فاتورة: `max(0, مستحق − مدفوع)`؛ دفعة زائدة لفاتورة لا تُخفي رفض أخرى.
- للـbordereau المدفوع: الرقم المعروض هو المال الحقيقي `مستحق − mont_vir`، والفرق بينه وبين مجموع فروق الفواتير يُعرض «Écart non détaillé». (تحقق 2026-11-28: الرقمان متساويان في `023526` و`022626`؛ في `023926` الفرق 5 دج = FAE لم تُدفع على إحدى الفاتورتين الجزئيتين.)
- النتائج الحقيقية للتحقق: `023626` مدفوع كاملاً · `023526` جزئيتان، 1 161,44 دج · `023926` جزئيتان، 16 944,16 دج · `022626` 5 جزئية + 5 مرفوضة، 26 477,39 دج · `024426` (En paiement) فاتورة مرفوضة واحدة قبل وصول التحويل.

### 5.6 Solde

```
Solde = Σ (مستحق الـbordereaux المغلقة التي لم تُدفع بعد)
      + Σ (المبالغ المرفوضة في الـbordereaux المدفوعة)          ← قابلة للاسترجاع بـcomplément
```

نعرض الرقمين منفصلين: «En attente de paiement» و«Rejeté». الفواتير الملغاة يدوياً خارج الحساب. CASNOS بلا حساب = خارج الحساب مع ملاحظة.

### 5.7 Autres factures

سطور في الكشف رقمها غير موجود في فواتير الـbordereau في CHIFA. تُعرض منفصلة (رقم، تاريخ، المؤمّن، المبلغ المدفوع)، ولا تدخل في أي مجموع.

---

## 6. الجلب (Agent)

### 6.1 المكوّنات (في `CHIFA.Agent/Paiements/`)

| الملف | الدور |
|---|---|
| `CnasSuiviClient.cs` | `GetEtatAsync(numBord)`، `GetJournalAsync(numBord, centre)`؛ حساب المفتاح؛ `HttpClient` واحد مع timeout 20 ث. |
| `CasnosClient.cs` | تسجيل الدخول + تجديد الـtoken + `GetBordereauxAsync` + `GetDecompteAsync`. |
| `PaiementStore.cs` | قراءة/كتابة الجداول في §4 (EF Core، upsert بالمفتاح). |
| `PaiementSync.cs` | منطق «ماذا نجلب»، يستعمل الاثنين ويسجّل كل محاولة. |
| `PaiementSyncWorker.cs` | `BackgroundService`: مرة يومياً. |

المنطق الصافي (حالات، مراحل، مبالغ، مطابقة) في `CHIFA.Services/Paiements/PaiementCalculator.cs` — static، بدون I/O، مغطّى بالاختبارات.

### 6.2 ماذا يُجلب يومياً

- الـbordereaux المغلقة في آخر 12 شهراً، و`Definitif = false`.
- الترتيب: الأحدث أولاً. حد أقصى 60 طلب في الدورة، وثانيتان بين الطلبات (لا نُثقل خدمة CNAS).
- `etatBordPS` أولاً؛ إذا صار «Payé» ولا كشف لدينا → `journal_Paiement`.
- بعد كشف ناجح ومدفوع: `Definitif = true` (لا يُعاد جلبه إلا عند الطلب اليدوي).
- الوقت: أول تشغيل بعد 09:00، مرة في اليوم. «آخر دورة» في `Setting` (`paiement.last_sync`) حتى لا يجلب SmartCHIFA والخدمة معاً.

### 6.3 عند الطلب

`RefreshPaiement(numBord)` يجلب الاثنين فوراً بغض النظر عن `Definitif`. حد: مرة كل دقيقة لكل bordereau.

ترتيب المصادر عند فتح التفاصيل (`PaiementService.DoitInterroger`): CHIFA أولاً، ثم ردود CNAS المحفوظة في smartchifa.db، وإن لم تُسأل CNAS عن هذا الـbordereau أبداً (مغلق، غير CASNOS) نسألها فوراً بنفس `RefreshPaiement`. القائمة لا تسأل CNAS أبداً: المهمة اليومية تملؤها.

### 6.4 الأخطاء

- أي فشل → سطر في `JournalFetchLog`، والكاش السابق **لا يُمسح**.
- 401/403 → توقف الدورة وتظهر رسالة في الإعدادات: «CNAS refuse l'accès».
- لا تسجيل لأسماء أو أرقام المؤمّنين في logs.

---

## 7. العقد بين Agent ↔ Gateway ↔ Mobile

### 7.1 `CHIFA.Contract`

methods جديدة (لا نغيّر القديمة حتى تعمل الـagents القديمة):

```csharp
public const string GetSuiviBordereaux   = nameof(GetSuiviBordereaux);   // SuiviQuery → SuiviPage
public const string GetPaiementBordereau = nameof(GetPaiementBordereau); // PaiementQuery → PaiementBordereauDto?
public const string SaveAnnulation       = nameof(SaveAnnulation);       // AnnulationRequest → FacturePaiementDto
```

```csharp
public record SuiviQuery(DateTime? From, DateTime? To, string? Etape, int Skip = 0, int Take = 50);
public record SuiviPage(int Total, IReadOnlyList<SuiviBordereauDto> Items, SoldeDto Solde);
public record SoldeDto(decimal EnAttente, decimal Rejete, int NbEnAttente, int NbAvecRejets, DateTime? DerniereSync);

public record SuiviBordereauDto(
    string NumBord, string? Centre, string Source,
    string Etape, string? Resultat,                         // §5.4, §5.5
    DateTime? DateCloture, DateTime? DateDepot, DateTime? DateLiquidation,
    DateTime? DateValidation, DateTime? DateVirement,
    int NbFactures, decimal MontantDu, decimal MontantVire,
    int NbRejets, decimal MontantRejete, bool DetailDisponible, DateTime? FetchedAt);

public record PaiementQuery(string NumBord, bool Refresh = false);

public record PaiementBordereauDto(
    SuiviBordereauDto Bordereau,
    IReadOnlyList<FacturePaiementDto> Factures,
    IReadOnlyList<AutreFactureDto> AutresFactures,
    string? Avertissement);                                  // "Détail non disponible : CNAS ne répond pas (12/11 10:05)"

public record FacturePaiementDto(
    string NumFact, string? Malade, string? NumAssure, DateTime? DateFact,
    decimal MontantDu, decimal? MontantPaye, decimal? Difference,
    string Statut, string? AnnuleePar, DateTime? AnnuleeLe, string? Motif);

public record AutreFactureDto(string NumFact, string? NumAssure, DateTime? DateFact, decimal MontantPaye);

public record AnnulationRequest(string NumFact, string NumBord, bool Annulee, string? Motif, string Par);
```

### 7.2 Gateway

في `OfficineEndpoints.cs`، كلها `RequireOwner()` (هاتف الموظف لا يرى المدفوعات):

```
GET  /bordereaux?from&to&etape&rejets&attente&skip&take
GET  /bordereaux/{num}?refresh=true|false
POST /bordereaux/{num}/annulations|false
POST /factures/{num}/annulation
```

`Par` في طلب الإلغاء يملؤه الـgateway من اسم الجهاز المسجّل، وليس من الهاتف.

### 7.3 الإشعارات (`AlertTracker`)

| المفتاح | متى | النص |
|---|---|---|
| `paid:{num}` | أول مرة تصير مرحلته «Payé» (تحويل CNAS أو `mont_vir`)، من `SuiviBordereau` | «Bordereau N° 023926 payé» : «Virement de 818 391 DA · 16 944 DA non payés · CNAS» → يفتح `bordereaux/{num}` |
| `rejets:{num}` | أول كشف فيه Rejetée/Payée partiellement | «023926 : 2 factures rejetées, 16 944,16 DA» → يفتح `bordereaux/{num}` |
| `closed:{num}` | خروجه من قائمة المفتوحة في CHIFA | عدد الفواتير و`MontantDu` → يفتح `bordereaux/{num}` |

نفس منطق اليوم: أول تشغيل لا يُرسل إشعارات عن القديم، وأكثر من 4 في دورة واحدة → إشعار ملخّص واحد.

---

## 8. الواجهات

### 8.1 سطح المكتب (SmartCHIFA)

**شاشة BORDEREAUX** (`BorderauxUC`):

- شريط علوي: Solde (reste à recevoir، en attente، non payé) + «CNAS consultée». على جهاز ثانوي: رسالة أن ردود CNAS على الجهاز الرئيسي.
- أعمدة: «Étape»، «Résultat»، «Viré»، «Payé le»، «Non payé» (ألوان `Ton` عبر `RowColors.Apply`). عمودا CHIFA `State` و`Virment` مخفيان لأن «Étape» و«Viré» يحلّان محلهما.
- الجهاز الثانوي يحسب نفس المراحل والنتيجة بـ`PaiementService.GetSuiviSansCnasAsync` (CHIFA وحده، دون فتح smartchifa.db).
- نقر مزدوج أو Entrée (الجهاز الرئيسي فقط) → `PaiementForm`.

**`PaiementForm`**: رأس بالمرحلة والنتيجة والمبالغ والخط الزمني (`Libelles.Chronologie`)، جدول الفواتير ملوّن بحالتها، «Annuler la facture…» / «Restaurer»، وتبويب «Autres factures payées».

### 8.2 الهاتف (CHIFA.Mobile)

- صفحة **`/bordereaux`** (Bordereaux et paiements، في شريط التبويب): بطاقة Solde + فترات (3/6/12 شهراً، سنتان) + فلاتر (Tous / Avec rejets / En paiement / Payés / En attente؛ `?filtre=rejets|paiement|payes|attente` لروابط الإشعارات) + بطاقة لكل bordereau بالمستحق والمحوّل وغير المدفوع وشارات `BordereauStatut`. كل بطاقة تفتح `/bordereaux/{num}`.
- صفحة **`/bordereaux/{num}`**: غير المدفوع أو المحوّل أو المستحق، شارات الحالة، تفصيل `MontantsDus`، الخط الزمني بـ«✓» للمراحل بلا تاريخ، زر «Interroger la CNAS maintenant»، الفواتير المرفوضة والجزئية أولاً (فلاتر Rejets / Payées / Annulées / Toutes) وكل اسم يفتح الفاتورة، إلغاء/استرجاع مع السبب، و«Autres factures payées».
- لا عرض احتياطي: إذا كان SmartCHIFA على حاسوب الصيدلية أقدم من هذه الصفحات، يرد الـgateway بـ424 وتعرض الصفحة رسالته «Mettez à jour SmartCHIFA…».

### 8.3 الإعدادات (سطح المكتب، الجهاز الرئيسي)

قسم «Suivi des paiements»:
- CNAS: حالة الاتصال (آخر نجاح/خطأ) + زر «Tester».
- CASNOS: رقم الصيدلية، اسم المستخدم، كلمة المرور → «Tester et enregistrer».
- تفعيل/إيقاف الجلب اليومي.

---

## 9. الاختبارات

`CHIFA.Tests/Paiements/`:

- `PaiementCalculatorTests`: كل حالة في §5.3 بالترتيب؛ الإلغاء يغلب الكل؛ هامش 1 دج (0.99 / 1.00)؛ لا «Payée» بدون سطر؛ دفعة زائدة؛ كشف فارغ ≠ «لا رفض».
- المطابقة: أصفار بادئة، مسافات، أرقام مكررة، Autres factures.
- مراحل §5.4: تواريخ 1900، احتياط `mont_vir`.
- تحليل `etatBordPS` (5 حقول، حقول ناقصة، رد فارغ) وتحليل سطور الكشف (مبالغ نصية بنقطة/فاصلة).
- `CnasSuiviClient` مع `HttpMessageHandler` وهمي: 200، 401، timeout، JSON تالف → كاش لا يُمسح وسطر في السجل.
- `PaiementStore`: migration على SQLite مؤقت، upsert، سجل الإلغاء.
- Gateway: `RoleTests` — الموظف يحصل على 403 للـendpoints الثلاثة.
- اختبار قبول يدوي: 3 bordereaux حقيقية (كامل / مع رفض / جزئي) ومقارنة الأرقام مع ما يعرضه CHIFA في «Suivi bordereau».

---

## 10. مراحل التنفيذ

| المرحلة | المحتوى | يعتمد على |
|---|---|---|
| **1. الأساس** | `PaiementCalculator` + اختباراته؛ جداول SQLite + migration؛ `CnasSuiviClient` + تحقق FAE على كشف حقيقي (§5.1). | موافقة B1، B2 |
| **2. الجلب والعرض** | `PaiementSync` + Worker؛ عقد الـagent؛ endpoints الـgateway؛ شاشة سطح المكتب + نافذة التفاصيل؛ صفحتا الهاتف؛ الإلغاء اليدوي. | 1 |
| **3. الإشعارات وCASNOS** | `rejets:{num}` في `AlertTracker`؛ `CasnosClient` + إعداداته. | 2، B3 |

كل مرحلة تُختبر في التطبيق (سطح المكتب + الهاتف في المتصفح) قبل الـcommit.

---

## 11. خارج النطاق

- أي كتابة في قاعدة CHIFA أو على خادم PostgreSQL الخاص بها.
- تصدير Excel.
- إشعار «غير مدفوع منذ N يوم».
- إيداع complément أو أي إجراء عند CNAS.
- الأجهزة الثانوية تسأل الـagent عن التفاصيل (لاحقاً).

---

## سجل التغييرات

| النسخة | التاريخ | التغيير |
|---|---|---|
| 1.0 | 2026-11-28 | المسودة الأولى بعد الاتفاق على D1–D11. |
