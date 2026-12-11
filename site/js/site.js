// Kardashev - site vitrine. Trois choses, sans dépendance :
// 1. l'échelle de Kardashev suit le défilement (indice, type, zone de couleur) ;
// 2. le bouton du système détecté passe devant ;
// 3. la version et la date viennent de la dernière release GitHub, avec un repli s'il n'y en a pas.
(function () {
  "use strict";

  var root = document.documentElement;
  var RELEASE_API = "https://api.github.com/repos/hugoblanc/kardashev/releases/latest";

  // ---- 1. L'échelle ----

  var marks = Array.prototype.slice.call(document.querySelectorAll("[data-k]"));
  var valueEl = document.querySelector("[data-k-value]");
  var typeEl = document.querySelector("[data-k-type]");
  var rungs = Array.prototype.slice.call(document.querySelectorAll(".rung a"));
  var tops = [];
  var ticking = false;
  // The passages between two ages are scenes pinned to the window: --p says how far the visitor is through each.
  var stages = Array.prototype.slice.call(document.querySelectorAll("[data-progress]"));
  var altitudeEl = document.querySelector("[data-altitude]");
  var still = window.matchMedia("(prefers-reduced-motion: reduce)");
  var spans = [];
  // Without this class the scenes are one still screen each: no script, or a visitor who asked for less motion.
  if (stages.length && !still.matches) root.classList.add("staged");

  function measure() {
    tops = marks.map(function (el) {
      return { top: el.getBoundingClientRect().top + window.scrollY, k: parseFloat(el.dataset.k), zone: el.dataset.zone };
    });
    spans = stages.map(function (el) {
      var box = el.getBoundingClientRect();
      return { el: el, top: box.top + window.scrollY, height: box.height };
    });
  }

  function stage() {
    spans.forEach(function (span) {
      // 0 when the scene enters by the bottom of the window, 1 when its last screen is in place.
      var travelled = (window.scrollY + window.innerHeight - span.top) / Math.max(1, span.height);
      var p = root.classList.contains("staged") ? Math.min(1, Math.max(0, travelled)) : 1;
      span.el.style.setProperty("--p", p.toFixed(3));
      if (altitudeEl && span.el.contains(altitudeEl)) altitudeEl.textContent = String(Math.round(p * p * 400));
    });
  }

  // The rungs are evenly spaced on the rail whatever the gap between their indices: 0.7, I, II, III.
  function climb(k) {
    if (k <= 1) return (k - 0.7) / 0.3 / 3;
    return (1 + (k - 1)) / 3;
  }

  function typeName(k) {
    if (k >= 3) return "Type III";
    if (k >= 2) return "Type II";
    if (k >= 1) return "Type I";
    return "Type 0";
  }

  function update() {
    ticking = false;
    stage();
    if (!tops.length) return;
    // The reading line sits a little above the middle of the window: a section counts once its title is comfortably in view.
    var line = window.scrollY + window.innerHeight * 0.4;
    var i = 0;
    while (i < tops.length - 1 && tops[i + 1].top <= line) i++;
    var here = tops[i], next = tops[i + 1];
    var k = here.k;
    if (next && next.top > here.top) k += (next.k - here.k) * Math.min(1, Math.max(0, (line - here.top) / (next.top - here.top)));
    if (line < tops[0].top) k = tops[0].k;
    if (valueEl) valueEl.textContent = k.toFixed(2).replace(".", ",");
    if (typeEl) typeEl.textContent = typeName(k);
    root.style.setProperty("--climb", Math.min(1, Math.max(0, climb(k))).toFixed(4));
    if (root.dataset.zone !== here.zone) root.dataset.zone = here.zone;
    var theme = document.querySelector('meta[name="theme-color"]');
    if (theme) theme.setAttribute("content", getComputedStyle(root).getPropertyValue("--bg").trim() || "#f1eee3");
    var current = k >= 3 ? "#galaxie" : k >= 2 ? "#systeme" : k >= 1 ? "#orbite" : "#terre";
    rungs.forEach(function (a) {
      if (a.getAttribute("href") === current) a.setAttribute("aria-current", "true");
      else a.removeAttribute("aria-current");
    });
  }

  function onScroll() {
    if (ticking) return;
    ticking = true;
    requestAnimationFrame(update);
  }

  if (marks.length) {
    measure();
    update();
    window.addEventListener("scroll", onScroll, { passive: true });
    window.addEventListener("resize", function () { measure(); onScroll(); });
    window.addEventListener("load", function () { measure(); onScroll(); });
    // Lazy pictures change the height of the page as they load.
    if ("ResizeObserver" in window) new ResizeObserver(function () { measure(); onScroll(); }).observe(document.body);
  }

  // ---- 1 bis. Le film de l'en-tête ----
  // The picture is the page; the film comes on top once it plays, and never for a visitor who asked for less motion or less data.

  var film = document.querySelector("[data-film]");
  var saving = navigator.connection && navigator.connection.saveData;
  // On a phone the picture is a portrait crop that the film does not match: the picture stays.
  if (film && !still.matches && !saving && window.matchMedia("(min-width: 701px)").matches) {
    var toggle = document.querySelector("[data-film-toggle]");
    // The button only shows once the film really plays: a browser may refuse to start it.
    film.addEventListener("playing", function () {
      film.classList.add("is-playing");
      if (toggle) toggle.hidden = false;
    }, { once: true });
    var source = document.createElement("source");
    source.src = film.dataset.film;
    source.type = "video/mp4";
    film.appendChild(source);
    var started = film.play();
    if (started && started.catch) started.catch(function () {});
    if (toggle) {
      toggle.addEventListener("click", function () {
        var paused = film.paused;
        if (paused) film.play(); else film.pause();
        toggle.textContent = paused ? "Mettre le film en pause" : "Relancer le film";
      });
    }
  }

  // ---- 2. Le système du visiteur ----

  function detectOs() {
    var platform = (navigator.userAgentData && navigator.userAgentData.platform) || navigator.platform || "";
    var agent = navigator.userAgent || "";
    if (/iPhone|iPad|iPod|Android/i.test(agent) || (/Mac/i.test(platform) && navigator.maxTouchPoints > 1)) return "mobile";
    if (/Mac/i.test(platform)) return "mac";
    if (/Win/i.test(platform)) return "windows";
    return "other";
  }

  var os = detectOs();
  var names = { mac: "Mac", windows: "Windows" };
  var hint = document.querySelector("[data-os-hint]");
  if (names[os]) {
    var mine = document.querySelector('[data-os="' + os + '"]');
    var help = document.querySelector('[data-os-help="' + os + '"]');
    if (mine) mine.classList.add("is-yours");
    if (help) help.classList.add("is-yours");
    var primary = document.querySelector('[data-download="primary"]');
    if (primary && mine) {
      primary.textContent = "Télécharger pour " + names[os];
      primary.href = mine.href;
    }
    // The top bar's button downloads too: the visitor should not have to scroll to get the game.
    var top = document.querySelector('[data-download="top"]');
    if (top && mine) {
      top.textContent = "Télécharger pour " + names[os];
      top.href = mine.href;
    }
    if (hint) {
      hint.textContent = "Vous êtes sur " + names[os] + " : c'est le premier bouton.";
      hint.hidden = false;
    }
  } else if (hint) {
    hint.textContent = os === "mobile"
      ? "Kardashev se joue sur ordinateur, Mac ou Windows. Gardez cette page pour plus tard."
      : "Kardashev existe pour Mac et pour Windows.";
    hint.hidden = false;
  }

  // ---- 3. La dernière version ----

  var releaseEl = document.querySelector("[data-release]");
  var releaseLine = document.querySelector("[data-release-line]");

  function showRelease(tag, date) {
    var when = "";
    var d = date ? new Date(date) : null;
    if (d && !isNaN(d.getTime())) when = d.toLocaleDateString("fr-FR", { day: "numeric", month: "long", year: "numeric" });
    var version = "Version " + String(tag).replace(/^v/i, "");
    if (releaseEl) releaseEl.textContent = version + (when ? ", publiée le " + when + "." : ".") + " Le jeu se met ensuite à jour tout seul.";
    if (releaseLine) releaseLine.textContent = version + (when ? " du " + when : "") + ", pour Mac et Windows.";
  }

  function noRelease() {
    if (releaseEl) releaseEl.textContent = "La première version publique arrive. Si le téléchargement ne démarre pas encore, repassez bientôt, ou suivez le projet sur GitHub.";
  }

  if (releaseEl && "fetch" in window) {
    fetch(RELEASE_API, { headers: { Accept: "application/vnd.github+json" } })
      .then(function (response) {
        if (response.status === 404) { noRelease(); return null; }
        if (!response.ok) return null;
        return response.json();
      })
      .then(function (release) {
        // The tag is shown as text only (textContent), and only if it looks like a version.
        if (release && typeof release.tag_name === "string" && /^[\w.+-]{1,40}$/.test(release.tag_name)) showRelease(release.tag_name, release.published_at);
      })
      .catch(function () { /* Offline or rate limited: the default sentence stays. */ });
  }
})();
