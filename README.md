# Arabic Knowledge Search — تجربة قدرات OpenSearch على بيانات عربية

مشروع ASP.NET Core Web API (مع Swagger + واجهة HTML/CSS/JS بسيطة) لتجربة إمكانات
OpenSearch على بيانات عربية مأخوذة من SQL Server، مع دعم:

- **بحث نصي (Full-text / BM25)** مع تمييز (highlight) للكلمات المطابقة، باستخدام محلل `arabic` المدمج في OpenSearch.
- **بحث دلالي (Semantic / kNN)** عبر متجهات (embeddings) مولّدة من نموذج **bge-m3** محلياً عبر **Ollama**.
- **بحث هجين (Hybrid)** يدمج BM25 + kNN عبر ميزة `hybrid query` و `search pipeline` (neural-search plugin المدمج في OpenSearch).
- **بحث ضبابي (Fuzzy)** يتحمل الأخطاء الإملائية.
- **إكمال تلقائي (Autocomplete)** عبر `match_bool_prefix`.
- **مقالات مشابهة (More Like This)**.
- لوحة إدارة لإنشاء الفهرس، إنشاء الـ pipeline، ومزامنة البيانات من SQL Server دفعة دفعة.

> ⚠️ لم يتم بناء/تشغيل المشروع فعلياً في بيئة إعداد هذا الرد لأنها بيئة sandbox
> بدون اتصال بـ SQL Server / OpenSearch / Ollama ولا حتى بمستودع NuGet.
> الكود مكتوب ومُراجع بعناية، لكن يُفضّل تشغيل `dotnet build` أولاً لديك للتأكد
> من عدم وجود أخطاء طباعة بسيطة قبل الاعتماد عليه.

---

## 1) المتطلبات المسبقة

| الأداة | الاستخدام |
|---|---|
| .NET SDK 10 (أو 9/8 إن لم يتوفر 10 لديك) | تشغيل المشروع |
| SQL Server 2019 | قاعدة `ArabicKnowledge` وجدول `Articles` (لديك بالفعل) |
| OpenSearch (Docker) | محرك البحث — يعمل لديك حالياً على `localhost:9200` |
| Ollama + نموذج `bge-m3:latest` | توليد الـ embeddings محلياً |

إن احتجت تشغيل OpenSearch من جديد لأي سبب (نسخة single-node بدون أمان):

```bash
docker run -d --name opensearch -p 9200:9200 -p 9600:9600 \
  -e "discovery.type=single-node" \
  -e "DISABLE_SECURITY_PLUGIN=true" \
  -e "DISABLE_INSTALL_DEMO_CONFIG=true" \
  opensearchproject/opensearch:latest
```

وللتأكد من توفر نموذج bge-m3 في Ollama:

```bash
ollama pull bge-m3:latest
ollama list
```

---

## 2) الإعداد

عدّل إعدادات OpenSearch وOllama غير السرية في `appsettings.json`. لا تتضمن المستودعات سلسلة اتصال SQL Server؛ عيّن `ConnectionStrings__SqlServer` كمتغير بيئة على جهازك قبل التشغيل.

```json
{
  "OpenSearch": {
    "Uri": "http://localhost:9200",
    "IndexName": "arabic_articles",
    "PipelineName": "hybrid-search-pipeline"
  },
  "Ollama": {
    "Uri": "http://localhost:11434",
    "Model": "bge-m3:latest",
    "EmbeddingDimension": 1024
  }
}
```

> عند استخدام SQL Server، اضبط متغير البيئة `ConnectionStrings__SqlServer` على سلسلة الاتصال المناسبة لبيئتك، ولا تضفها إلى ملفات المستودع.

---

## 3) التشغيل

```bash
cd ArabicKnowledgeSearch
dotnet restore
dotnet run
```

- Swagger: `https://localhost:XXXX/swagger`
- الواجهة التجريبية: `https://localhost:XXXX/` (الصفحة الرئيسية)

> إن ظهرت مشكلة أن `net10.0` غير مثبت لديك، افتح `ArabicKnowledgeSearch.csproj`
> وغيّر `<TargetFramework>net10.0</TargetFramework>` إلى `net9.0` أو `net8.0` حسب ما لديك،
> الكود لا يستخدم أي ميزات خاصة بإصدار معين.

---

## 4) خطوات الاستخدام (بالترتيب)

1. **إنشاء الفهرس**: `POST /api/index/create?recreate=true`
   - ينشئ الفهرس `arabic_articles` مع محلل `arabic` لحقول `title`/`content`،
     وحقل `vector` من نوع `knn_vector` بأبعاد 1024 (متوافق مع bge-m3).

2. **إنشاء Hybrid Pipeline**: `POST /api/index/pipeline?textWeight=0.3&vectorWeight=0.7`
   - يُنشئ search pipeline لدمج نتائج BM25 والـ kNN (ضروري فقط لاستخدام `/api/search/hybrid`).
   - يمكنك تجربة أوزان مختلفة لمشاهدة تأثيرها على الترتيب.

3. **مزامنة البيانات**: `POST /api/index/sync?batchSize=25&maxRecords=200`
   - يقرأ المقالات من `dbo.Articles` صفحة صفحة، يولّد embedding لكل مقال عبر Ollama،
     ثم يفهرسها في OpenSearch عبر `_bulk`.
   - استخدم `maxRecords` لتجربة سريعة على عيّنة صغيرة قبل تشغيله على كامل الجدول
     (لأن توليد embeddings لكل مقال قد يستغرق وقتاً حسب حجم النص وسرعة جهازك).

4. **التحقق من الحالة**: `GET /api/index/status` يعرض عدد الوثائق المفهرسة.

5. **البحث**: جرّب أي من:
   - `GET /api/search/fulltext?q=...`
   - `GET /api/search/semantic?q=...`
   - `GET /api/search/hybrid?q=...`
   - `GET /api/search/fuzzy?q=...`
   - `GET /api/search/autocomplete?q=...`
   - `GET /api/search/similar/{id}`

يمكنك تجربة كل ما سبق مباشرة من الواجهة الرئيسية دون الحاجة لـ Swagger.

---

## 5) أفكار لتوسيع التجربة لاحقاً

- تجربة `space_type` مختلفة لحقل `knn_vector` (`l2`, `innerproduct`) ومقارنة جودة النتائج.
- تجربة `engine` مختلف (`faiss` بدل `nmslib`) ومقارنة الأداء.
- إضافة `edge_ngram` analyzer لحقل عنوان مخصص لتحسين الإكمال التلقائي.
- تفعيل RRF (Reciprocal Rank Fusion) كتقنية دمج بديلة في الـ pipeline بدل `arithmetic_mean`.
- قياس زمن الاستجابة (`tookMs` المعاد في كل استجابة) عبر أحجام بيانات مختلفة لفهم حدود الأداء.
- تجربة فهرسة نصوص عربية بمحلل `standard` مقابل `arabic` ومقارنة جودة نتائج BM25.

---

## 6) بنية المشروع

```
ArabicKnowledgeSearch/
├── Controllers/        # IndexController, SearchController
├── Services/            # منطق SQL / Embeddings / OpenSearch (فهرسة وبحث)
├── Models/               # Article, ArticleDocument, DTOs
├── Options/              # إعدادات OpenSearch و Ollama
├── wwwroot/              # الواجهة التجريبية (index.html, style.css, app.js)
├── Program.cs
└── appsettings.json
```
