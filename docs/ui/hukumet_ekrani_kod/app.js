/**
 * Yönetim ve Siyaset (Dîvân-ı Hümâyûn · 1792)
 * Oyun motorundan canlı veri güncellemek için:
 *   window.updateGovernmentUI(yeniVeriObjesi);
 */

const DEFAULT_GOVERNMENT_DATA = {
  date: "10 Ocak 1792",
  regime: "Mutlak Monarşi",
  monarch: {
    title: "PADİŞAH III. SELİM",
    portrait: "assets/portraits/selim_iii.jpg"
  },
  metrics: {
    legitimacy: 50,
    stability: 64
  },
  council: [
    {
      id: "seyhulislam",
      rank: "ŞEYHÜLİSLAM",
      name: "Mekkî Mehmed Efendi",
      stance: "Islahata taraftar",
      stanceType: "pro",
      desc: "İlmiye sınıfının başı; Nizâm-ı Cedîd layihalarına mutedil destek verir."
    },
    {
      id: "kaptan",
      rank: "KAPTÂN-I DERYÂ",
      name: "Giritli Hüseyin Paşa",
      stance: "Islahata taraftar",
      stanceType: "pro",
      desc: "Donanma-yı Hümâyûn'un modernleşmesini yürüten en güçlü ıslahatçılardandır."
    },
    {
      id: "yeniceri",
      rank: "YENİÇERİ AĞASI",
      name: "Arapzâde Ahmed Ağa",
      stance: "Islahata muhalif",
      stanceType: "opp",
      desc: "Ocağın imtiyazlarını korumaya odaklanır; yeni ordu teşkiline direnç gösterir."
    },
    {
      id: "kethuda",
      rank: "SADARET KETHÜDASI",
      name: "Mustafa Reşid Efendi",
      stance: "Islahata pek taraftar",
      stanceType: "pro",
      desc: "İç işleri ve Bâb-ı Âlî bürokrasisinde ıslahatların baş savunucusudur."
    },
    {
      id: "sadrazam",
      rank: "SADRAZAM",
      name: "Koca Yusuf Paşa",
      stance: "",
      stanceType: "vizier",
      isGrandVizier: true,
      portrait: "assets/portraits/koca_yusuf_pasa.jpg",
      desc: "Vezîr-i Âzam; Dîvân-ı Hümâyûn'un reisi ve Padişah'ın mutlak vekili."
    },
    {
      id: "defterdar",
      rank: "BAŞDEFTERDAR",
      name: "Mehmed Şerif Efendi",
      stance: "Islahatta mutedil",
      stanceType: "mod",
      desc: "İrad-ı Cedîd hazinesinin dengesini gözeterek temkinli ilerler."
    },
    {
      id: "reisulkuttab",
      rank: "REÎSÜLKÜTTÂB",
      name: "Abdullah Birrî Efendi",
      stance: "Islahatta mutedil",
      stanceType: "mod",
      desc: "Dış diplomasi ve kalemiye yazışmalarından sorumlu üst düzey devlet adamı."
    },
    {
      id: "nisanci",
      rank: "NİŞANCI",
      name: "Törensel pâye",
      stance: "Bîtaraf",
      stanceType: "neu",
      desc: "Tuğra çekme ve kanun teyidiyle görevli törensel makam."
    }
  ],
  factions: {
    support: [
      { name: "SARAY", influence: 20, consent: 80 },
      { name: "KALEMİYE", influence: 20, consent: 68 },
      { name: "ULEMA", influence: 15, consent: 54 }
    ],
    oppose: [
      { name: "ÂYÂNLAR", influence: 20, consent: 48 },
      { name: "YENİÇERİ OCAĞI", influence: 18, consent: 36 },
      { name: "ŞEHİR ESNAFI", influence: 7, consent: 44 }
    ]
  },
  summary: [
    { label: "Payitaht", value: "Kostantiniyye", note: "Topkapı Sarayı" },
    { label: "Rejim", value: "Mutlak Monarşi", note: "Osmanlı Hanedanı" },
    { label: "Meşruiyet", value: "%50", note: "Dîvân uyumu orta düzeyde" },
    { label: "İstikrar", value: "%64", note: "Ziştovi sonrası toparlanma" }
  ],
  laws: [
    { title: "Nizâm-ı Cedîd Ordusu", status: "Hazırlıkta", note: "Âyân ve Yeniçeri muhalefeti yüksek." },
    { title: "İrâd-ı Cedîd Hazinesi", status: "Görüşülüyor", note: "Başdefterdar mali denge şartı koşuyor." },
    { title: "Daimî Elçilikler", status: "Tasarı", note: "Avrupa başkentlerine ikamet elçileri." },
    { title: "Tersâne Islahatı", status: "Yürürlükte", note: "Kaptân-ı Deryâ denetiminde sürüyor." }
  ]
};

const SILHOUETTE_SVG = `
  <svg viewBox="0 0 100 130" class="silhouette-svg" aria-hidden="true">
    <path d="M50 18 C32 18 24 28 24 39 C24 46 31 49 36 51 C34 58 34 65 37 72 C32 76 16 86 10 128 H90 C84 86 68 76 63 72 C66 65 66 58 64 51 C69 49 76 46 76 39 C76 28 68 18 50 18Z"/>
  </svg>
`;

function renderGovernment(data) {
  document.getElementById("gov-date").textContent = data.date;
  document.getElementById("gov-regime").textContent = data.regime;
  document.getElementById("monarch-name").textContent = data.monarch.title;
  document.getElementById("monarch-portrait").src = data.monarch.portrait;

  document.getElementById("metric-legitimacy").textContent = `%${data.metrics.legitimacy}`;
  document.getElementById("bar-legitimacy").style.width = `${data.metrics.legitimacy}%`;
  document.getElementById("metric-stability").textContent = `%${data.metrics.stability}`;
  document.getElementById("bar-stability").style.width = `${data.metrics.stability}%`;

  // Vezirleri oluştur (sağdaki metrics-card sabit kalsın)
  const row = document.getElementById("council-row");
  const metricsCard = row.querySelector(".metrics-card");
  row.querySelectorAll(".minister-card").forEach((el) => el.remove());

  data.council.forEach((m) => {
    const card = document.createElement("article");
    card.className = "minister-card";
    card.dataset.id = m.id;

    if (m.isGrandVizier) {
      card.innerHTML = `
        <div class="brass-frame minister-frame minister-frame--vizier">
          <div class="vizier-inline-flags" aria-hidden="true">
            <img class="flip" src="assets/flags/sadrazam_1783.png" alt="" />
            <img src="assets/flags/sadrazam_1783.png" alt="" />
          </div>
          <img class="portrait-img" src="${m.portrait}" alt="${m.name}" />
        </div>
        <div class="plaque minister-plaque">
          <div class="m-rank">${m.rank}</div>
          <div class="m-name">${m.name}</div>
        </div>
      `;
    } else {
      const stanceCls = `stance-${m.stanceType || "neu"}`;
      card.innerHTML = `
        <div class="minister-flag-top" aria-hidden="true">
          <img src="assets/flags/vezir_blue_1783.png" alt="" />
        </div>
        <div class="brass-frame minister-frame">
          ${SILHOUETTE_SVG}
        </div>
        <div class="plaque minister-plaque">
          <div class="m-rank">${m.rank}</div>
          <div class="m-name">${m.name}</div>
          <div class="m-stance ${stanceCls}">${m.stance}</div>
        </div>
      `;
    }

    card.addEventListener("click", () => {
      row.querySelectorAll(".minister-card").forEach((c) => c.classList.remove("is-selected"));
      card.classList.add("is-selected");
      showInspector(m);
    });

    row.insertBefore(card, metricsCard);
  });

  // Zümreler
  renderFactions("factions-support", data.factions.support, "teal");
  renderFactions("factions-oppose", data.factions.oppose, "crimson");

  // Devlet Özeti
  const sGrid = document.getElementById("summary-grid");
  sGrid.innerHTML = data.summary.map((s) => `
    <div class="info-box">
      <h3>${s.label}</h3>
      <p>${s.value}</p>
      <small>${s.note}</small>
    </div>
  `).join("");

  // Kanunlar
  const lGrid = document.getElementById("laws-grid");
  lGrid.innerHTML = data.laws.map((l) => `
    <div class="info-box">
      <h3>${l.title}</h3>
      <p>${l.status}</p>
      <small>${l.note}</small>
    </div>
  `).join("");
}

function renderFactions(containerId, list, color) {
  const el = document.getElementById(containerId);
  el.innerHTML = list.map((f) => `
    <div class="faction-item">
      <div class="faction-name">${f.name}</div>
      <div class="faction-stats">Nüfuz %${f.influence} · Rıza %${f.consent}</div>
      <div class="faction-bar faction-bar--${color}">
        <span style="width: ${f.consent}%"></span>
      </div>
    </div>
  `).join("");
}

function showInspector(m) {
  const toast = document.getElementById("inspector-toast");
  document.getElementById("insp-title").textContent = m.rank;
  document.getElementById("insp-name").textContent = m.name;
  document.getElementById("insp-stance").textContent = m.stance ? `(${m.stance})` : "";
  document.getElementById("insp-desc").textContent = m.desc || "";
  toast.hidden = false;
}

// Sekme geçişleri
document.querySelectorAll(".tab").forEach((btn) => {
  btn.addEventListener("click", () => {
    const target = btn.dataset.tab;
    document.querySelectorAll(".tab").forEach((t) => {
      const active = t === btn;
      t.classList.toggle("is-active", active);
      t.setAttribute("aria-selected", active ? "true" : "false");
    });
    document.querySelectorAll(".tab-panel").forEach((p) => {
      p.classList.toggle("is-active", p.id === `panel-${target}`);
    });
  });
});

document.getElementById("insp-close").addEventListener("click", () => {
  document.getElementById("inspector-toast").hidden = true;
});

document.getElementById("close-btn").addEventListener("click", () => {
  window.dispatchEvent(new CustomEvent("government:close"));
});

// Oyun motoru entegrasyon API'si
window.updateGovernmentUI = (nextData) => {
  renderGovernment({ ...DEFAULT_GOVERNMENT_DATA, ...nextData });
};

renderGovernment(DEFAULT_GOVERNMENT_DATA);
