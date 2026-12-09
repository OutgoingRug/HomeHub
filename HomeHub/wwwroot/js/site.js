// HomeHub – společný JavaScript

(function () {
    "use strict";

    // Mobilní sidebar
    const sidebar = document.getElementById("sidebar");
    document.querySelectorAll("[data-sidebar-toggle]").forEach(btn =>
        btn.addEventListener("click", () => sidebar?.classList.toggle("open")));
    document.querySelectorAll("[data-sidebar-close]").forEach(el =>
        el.addEventListener("click", () => sidebar?.classList.remove("open")));

    // Přepínání motivu: glass (tmavý Liquid Glass) ↔ aero (světlý Frutiger Aero)
    const root = document.documentElement;
    document.querySelectorAll("[data-theme-toggle]").forEach(btn => {
        btn.addEventListener("click", () => {
            const theme = root.dataset.theme === "aero" ? "glass" : "aero";
            root.classList.add("theme-switching");
            root.dataset.theme = theme;
            root.setAttribute("data-bs-theme", theme === "aero" ? "light" : "dark");
            try { localStorage.setItem("hh-theme", theme); } catch { /* soukromý režim */ }
            setTimeout(() => root.classList.remove("theme-switching"), 450);
        });
    });

    // Úsporný režim efektů: plné ↔ úsporné (vypne rozmazání a odlesky skla)
    document.querySelectorAll("[data-effects-toggle]").forEach(btn => {
        btn.addEventListener("click", () => {
            const lite = root.classList.toggle("hh-lite");
            if (lite) unlight();
            try { localStorage.setItem("hh-effects", lite ? "lite" : "full"); } catch { /* soukromý režim */ }
        });
    });

    // Dynamické sklo: slabá záře přímo pod kurzorem.
    // Na prvek se zapisují jen dvě CSS proměnné (--mx, --my), nejvýš jednou za snímek.
    // Po odjetí kurzoru záře na posledním místě plynule zmizí (poloha se neresetuje).
    const GLASS = ".hh-card, .sidebar, .topbar, .btn-primary, .btn-icon, .btn-outline-secondary";
    let litEl = null;
    let pending = null;

    function unlight() {
        if (litEl) {
            litEl.classList.remove("is-lit");
            litEl = null;
        }
    }

    document.addEventListener("pointermove", e => {
        if (e.pointerType !== "mouse" || root.classList.contains("hh-lite")) return;
        if (!pending) requestAnimationFrame(() => {
            const ev = pending;
            pending = null;
            // Nejmenší skleněný prvek pod kurzorem (tlačítko v kartě má přednost před kartou)
            const el = ev.target instanceof Element ? ev.target.closest(GLASS) : null;
            if (el !== litEl) unlight();
            if (el) {
                // Nejdřív poloha, pak teprve zobrazení – záře se objeví rovnou pod kurzorem
                const r = el.getBoundingClientRect();
                el.style.setProperty("--mx", `${ev.clientX - r.left}px`);
                el.style.setProperty("--my", `${ev.clientY - r.top}px`);
                if (el !== litEl) { litEl = el; el.classList.add("is-lit"); }
            }
        });
        pending = e;
    }, { passive: true });
    document.addEventListener("pointerleave", unlight);
    window.addEventListener("blur", unlight);

    // Kopírování do schránky: <button data-copy="#elementId">
    document.querySelectorAll("[data-copy]").forEach(btn => {
        btn.addEventListener("click", async () => {
            const target = document.querySelector(btn.dataset.copy);
            if (!target) return;
            const text = target.dataset.value ?? target.textContent.trim();
            try {
                await navigator.clipboard.writeText(text);
                const original = btn.innerHTML;
                btn.textContent = "Zkopírováno";
                setTimeout(() => (btn.innerHTML = original), 1500);
            } catch {
                // Schránka nemusí fungovat přes http v LAN – aspoň označíme text.
                const range = document.createRange();
                range.selectNodeContents(target);
                const sel = window.getSelection();
                sel.removeAllRanges();
                sel.addRange(range);
            }
        });
    });

    // Automatické obnovení stránky: <div data-auto-refresh="30"></div>
    const refreshHost = document.querySelector("[data-auto-refresh]");
    if (refreshHost) {
        const seconds = parseInt(refreshHost.dataset.autoRefresh, 10);
        if (seconds > 0) {
            setTimeout(() => {
                if (document.visibilityState === "visible") location.reload();
            }, seconds * 1000);
            // Po návratu na záložku hned načíst aktuální data.
            let wasHidden = false;
            document.addEventListener("visibilitychange", () => {
                if (document.visibilityState === "hidden") wasHidden = true;
                else if (wasHidden) location.reload();
            });
        }
    }
})();
