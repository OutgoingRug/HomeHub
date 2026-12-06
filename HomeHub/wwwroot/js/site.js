// HomeHub – společný JavaScript

(function () {
    "use strict";

    // Mobilní sidebar
    const sidebar = document.getElementById("sidebar");
    document.querySelectorAll("[data-sidebar-toggle]").forEach(btn =>
        btn.addEventListener("click", () => sidebar?.classList.toggle("open")));
    document.querySelectorAll("[data-sidebar-close]").forEach(el =>
        el.addEventListener("click", () => sidebar?.classList.remove("open")));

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
