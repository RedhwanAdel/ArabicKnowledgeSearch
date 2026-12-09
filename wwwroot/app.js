const API = {
  createIndex: (recreate) => `/api/index/create?recreate=${recreate}`,
  deleteIndex: () => `/api/index`,
  createPipeline: () => `/api/index/pipeline`,
  sync: (batchSize, maxRecords) =>
    `/api/index/sync?batchSize=${batchSize}${maxRecords ? `&maxRecords=${maxRecords}` : ""}`,
  status: () => `/api/index/status`,
  search: (type, q, size) => `/api/search/${type}?q=${encodeURIComponent(q)}&size=${size}`,
  similar: (id, size) => `/api/search/similar/${encodeURIComponent(id)}?size=${size}`,
};

const logBox = document.getElementById("admin-log");
const resultsBox = document.getElementById("results");
const searchMeta = document.getElementById("search-meta");

function log(label, data) {
  const time = new Date().toLocaleTimeString("ar-EG");
  const line = `[${time}] ${label}\n${JSON.stringify(data, null, 2)}\n`;
  logBox.textContent = line + "\n" + logBox.textContent;
}

async function callApi(method, url) {
  const res = await fetch(url, { method });
  let body;
  try {
    body = await res.json();
  } catch {
    body = { message: await res.text() };
  }
  if (!res.ok) {
    throw new Error(body?.message || `فشل الطلب: ${res.status}`);
  }
  return body;
}

// ---------- لوحة الإدارة ----------

document.getElementById("btn-create-index").addEventListener("click", async () => {
  try {
    const data = await callApi("POST", API.createIndex(true));
    log("✅ إنشاء الفهرس", data);
  } catch (e) {
    log("❌ خطأ في إنشاء الفهرس", { error: e.message });
  }
});

document.getElementById("btn-create-pipeline").addEventListener("click", async () => {
  try {
    const data = await callApi("POST", API.createPipeline());
    log("✅ إنشاء Hybrid Pipeline", data);
  } catch (e) {
    log("❌ خطأ في إنشاء الـ pipeline", { error: e.message });
  }
});

document.getElementById("btn-sync").addEventListener("click", async () => {
  const batchSize = document.getElementById("batch-size").value || 25;
  const maxRecords = document.getElementById("max-records").value || "";
  log("⏳ جارِ المزامنة من SQL Server...", { batchSize, maxRecords: maxRecords || "الكل" });
  try {
    const data = await callApi("POST", API.sync(batchSize, maxRecords));
    log("✅ نتيجة المزامنة", data);
  } catch (e) {
    log("❌ خطأ في المزامنة", { error: e.message });
  }
});

document.getElementById("btn-status").addEventListener("click", async () => {
  try {
    const data = await callApi("GET", API.status());
    log("ℹ️ حالة الفهرس", data);
  } catch (e) {
    log("❌ خطأ في جلب الحالة", { error: e.message });
  }
});

document.getElementById("btn-delete-index").addEventListener("click", async () => {
  if (!confirm("هل أنت متأكد من حذف الفهرس بالكامل؟")) return;
  try {
    const data = await callApi("DELETE", API.deleteIndex());
    log("🗑️ حذف الفهرس", data);
  } catch (e) {
    log("❌ خطأ في حذف الفهرس", { error: e.message });
  }
});

// ---------- لوحة البحث ----------

async function runSearch() {
  const q = document.getElementById("search-input").value.trim();
  const type = document.getElementById("search-type").value;
  const size = document.getElementById("search-size").value || 10;

  if (!q) {
    searchMeta.textContent = "الرجاء إدخال نص للبحث.";
    return;
  }

  searchMeta.textContent = "⏳ جاري البحث...";
  resultsBox.innerHTML = "";

  try {
    const data = await callApi("GET", API.search(type, q, size));
    renderResults(data);
  } catch (e) {
    searchMeta.textContent = `❌ ${e.message}`;
  }
}

document.getElementById("btn-search").addEventListener("click", runSearch);
document.getElementById("search-input").addEventListener("keydown", (e) => {
  if (e.key === "Enter") runSearch();
});

function renderResults(data) {
  searchMeta.textContent = `نوع البحث: ${data.queryType} — عدد النتائج: ${data.total} — المدة: ${data.tookMs} ms`;

  if (!data.hits || data.hits.length === 0) {
    resultsBox.innerHTML = `<div class="empty-state">لا توجد نتائج مطابقة.</div>`;
    return;
  }

  resultsBox.innerHTML = data.hits
    .map((hit) => {
      const snippet =
        hit.highlights && hit.highlights.length > 0
          ? hit.highlights.join(" … ")
          : truncate(hit.content, 220);

      return `
        <div class="hit-card">
          <div class="hit-header">
            <h3>${escapeHtml(hit.title || "(بدون عنوان)")}</h3>
            <span class="hit-score">score: ${hit.score.toFixed(3)}</span>
          </div>
          <div class="hit-content">${snippet}</div>
          <div class="hit-footer">
            <span>id: ${escapeHtml(hit.id)}${hit.sourceId ? ` · sourceId: ${escapeHtml(hit.sourceId)}` : ""}</span>
            <span style="display:flex; gap:8px; align-items:center;">
              ${hit.url ? `<a href="${escapeAttr(hit.url)}" target="_blank">فتح المصدر ↗</a>` : ""}
              <button class="similar-btn" data-id="${escapeAttr(hit.id)}">مقالات مشابهة</button>
            </span>
          </div>
        </div>`;
    })
    .join("");

  document.querySelectorAll(".similar-btn").forEach((btn) => {
    btn.addEventListener("click", async () => {
      const id = btn.getAttribute("data-id");
      searchMeta.textContent = "⏳ جاري البحث عن مقالات مشابهة...";
      try {
        const data = await callApi("GET", API.similar(id, 10));
        renderResults(data);
      } catch (e) {
        searchMeta.textContent = `❌ ${e.message}`;
      }
    });
  });
}

function truncate(text, max) {
  if (!text) return "";
  const clean = escapeHtml(text);
  return clean.length > max ? clean.slice(0, max) + "…" : clean;
}

function escapeHtml(str) {
  if (!str) return "";
  return str
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;");
}

function escapeAttr(str) {
  return escapeHtml(str).replace(/"/g, "&quot;");
}
