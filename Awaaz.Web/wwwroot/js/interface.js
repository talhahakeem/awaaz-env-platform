"use strict";
const reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)");
const searchDialog = document.querySelector("#quick-search");
document.getElementById("open-search").onclick = event => {
    if (event.ctrlKey || event.metaKey) return;
    event.preventDefault();
    searchDialog.showModal();
};
searchDialog.querySelector("button.btn-close").onclick = () => searchDialog.close();
document.addEventListener("keydown", event => {
    if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "k" && !document.querySelector("dialog[open],.offcanvas.show")) {
        event.preventDefault();
        searchDialog.showModal();
    }
});

function notice(text) {
    const element = document.createElement("div");
    element.className = "notice";
    element.innerHTML = '<span></span><button type="button" class="btn-close" aria-label="Dismiss"></button>';
    element.firstChild.textContent = text;
    document.querySelector("#notices").append(element);
    setTimeout(() => element.remove(), 6000);
}
document.querySelector("#notices").onclick = event => event.target.closest("button")?.parentElement.remove();
document.querySelector("[data-print]")?.addEventListener("click", () => window.print());
document.querySelector("[data-share]")?.addEventListener("click", async event => {
    const link = event.currentTarget.dataset.share;
    try {
        await navigator.clipboard.writeText(link);
        notice("Verification link copied");
    } catch { window.prompt("Copy this verification link", link); }
});

const statusLink = document.getElementById("platform-status");
if ("IntersectionObserver" in window) {
    const observer = new IntersectionObserver(entries => {
        for (const { target, isIntersecting } of entries) {
            if (!isIntersecting) continue;
            observer.unobserve(target);
            if (target === statusLink) {
                fetch(statusLink.href, {cache:"no-store"}).then(r => r.ok ? r.json() : null).then(data => {
                    if (data?.status === "Healthy") {
                        statusLink.classList.add("online");
                        statusLink.lastChild.textContent = "App online";
                    }
                }).catch(() => {});
            } else if (!reducedMotion.matches) target.classList.add("reveal");
        }
    });
    observer.observe(statusLink);
    document.querySelectorAll(".chapter,.final-band").forEach(el => observer.observe(el));
}

document.querySelectorAll(".filter-pills a").forEach(link => {
    if (new URL(link.href).searchParams.get("status") === new URL(location.href).searchParams.get("status"))
        link.setAttribute("aria-current", "page");
});
document.querySelectorAll(".kpis .card-body").forEach(body => {
    const label = body.firstElementChild.textContent;
    const icon = /event/i.test(label) ? "leaf" : /user|registr|volunteer|organization/i.test(label) ? "people" :
        /complaint|noise/i.test(label) ? "voice" : /evidence/i.test(label) ? "book" : "award";
    body.insertAdjacentHTML("beforeend", '<span class="glyph"><svg class="icon" aria-hidden="true"><use href="#' + icon + '"/></svg></span>');
});
document.querySelectorAll("main table").forEach(table => {
    let box = table.closest(".table-responsive");
    if (!box) {
        box = document.createElement("div");
        box.className = "table-responsive";
        table.before(box);
        box.append(table);
    }
    const rows = [...table.querySelectorAll("tbody tr")];
    const labels = [...table.querySelectorAll("thead th")].map(th => th.textContent.trim());
    for (const row of rows) {
        [...row.cells].forEach((cell, i) => {
            if (labels[i]) cell.dataset.label = labels[i];
            if (/^(Volunteer|Organization|Reporter|Name)$/.test(labels[i]) && cell.textContent.trim()) {
                const initials = document.createElement("span");
                initials.setAttribute("aria-hidden", "true");
                initials.className = "initials";
                initials.textContent = cell.textContent.trim().split(/\s+/).slice(0,2).map(s => s[0]).join("").toUpperCase();
                const identity = document.createElement("span");
                identity.className = "identity";
                const name = document.createElement("span");
                name.append(...cell.childNodes);
                identity.append(initials, name);
                cell.append(identity);
            }
        });
    }
    if (rows.length < 2) return;
    const tools = document.createElement("div");
    tools.className = "table-tools";
    tools.innerHTML = '<input class="form-control" type="search" aria-label="Filter rows on this page" placeholder="Filter rows on this page"><output></output>';
    box.before(tools);
    const [input, result] = tools.children;
    const pages = Math.ceil(rows.length / 10);
    let page = 1;
    const localPaging = pages > 1 && !document.querySelector("main .pagination");
    function pager(label, step) {
        const button = document.createElement("button");
        button.type = "button";
        button.className = "btn btn-outline-success btn-sm";
        button.textContent = label;
        button.onclick = () => { page += step; render(); };
        if (localPaging) tools.append(button);
        return button;
    }
    const prev = pager("Previous", -1);
    const next = pager("Next", 1);
    function render() {
        const term = input.value.trim().toLowerCase();
        let count = 0;
        for (const row of rows) {
            const match = [...row.cells].some(cell => (cell.querySelector(".identity > span:last-child") || cell).textContent.toLowerCase().includes(term));
            row.hidden = !match || (localPaging && Math.floor(count / 10) !== page - 1);
            if (match) count++;
        }
        prev.disabled = page === 1;
        next.disabled = page * 10 >= count;
        result.textContent = count ? count + (count === 1 ? " result" : " results") : "No matches. Clear your filter.";
    }
    input.oninput = () => { page = 1; render(); };
    render();
});
document.querySelectorAll("td, dd, .badge").forEach(cell => {
    if (cell.children.length) return;
    const status = cell.textContent.trim();
    if (!/^(Pending|Approved|Accepted|Attended|Resolved|Registered|Rejected|Cancelled|Archived|Published|Draft|In ?Review|In Progress|Forwarded|PendingApproval)$/i.test(status)) return;
    const badge = cell.classList.contains("badge") ? cell : document.createElement("span");
    badge.classList.add("badge");
    badge.dataset.tone = /Approved|Resolved|Attended|Published|Accepted|Registered/i.test(status) ? "positive"
        : /Rejected|Cancelled/i.test(status) ? "negative" : /Pending|Draft/i.test(status) ? "waiting" : "neutral";
    badge.textContent = status.replace(/([a-z])([A-Z])/g, "$1 $2");
    if (badge !== cell) cell.replaceChildren(badge);
});

document.querySelectorAll("canvas[data-chart]").forEach(canvas => {
    const rows = [...canvas.closest("section").querySelectorAll(".chart-value")];
    if (!window.Chart) {
        canvas.parentElement.hidden = true;
        canvas.closest("section").querySelector("details").open = true;
        return;
    }
    const css = getComputedStyle(document.documentElement);
    const palette = ["--emerald","--blue","--gold","--violet","--red"].map(key => css.getPropertyValue(key).trim());
    Chart.defaults.font.family = "Inter, system-ui, sans-serif";
    const trend = canvas.dataset.chart === "Trend";
    const ring = canvas.dataset.chart === "Breakdown";
    const gradient = canvas.getContext("2d").createLinearGradient(0,0,0,210);
    gradient.addColorStop(0, palette[0] + "55");
    gradient.addColorStop(1, palette[0] + "02");
    new Chart(canvas, {
        type: trend ? "line" : ring ? "doughnut" : "bar",
        data: {
            labels: rows.map(r => r.firstElementChild.textContent),
            datasets: [{
                data: rows.map(r => Number(r.lastElementChild.textContent)),
                borderColor: trend ? palette[0] : "white", borderWidth: 2, borderRadius: 7,
                backgroundColor: trend ? gradient : ring && rows.length === 5 ? [palette[2], palette[1], palette[3], palette[0], palette[4]] : palette, pointBackgroundColor: palette[0],
                fill: trend, tension: .32, maxBarThickness: 38
            }]
        },
        options: {
            responsive: true, maintainAspectRatio: false, animation: reducedMotion.matches ? false : {duration:500},
            plugins: {
                legend: {display:ring,position:"bottom",labels:{usePointStyle:true,boxWidth:8,font:{family:"Inter",size:11}}},
                tooltip: {backgroundColor:css.getPropertyValue("--forest").trim(),padding:12,cornerRadius:10}
            },
            scales: ring ? {} : {
                x:{grid:{display:false},ticks:{maxRotation:0,callback:function(i){const l=this.getLabelForValue(i);return trend?l.slice(0,3):l;}}},
                y:{beginAtZero:true,ticks:{precision:0},border:{display:false}}
            }
        }
    });
});
