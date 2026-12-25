// runs before the page is drawn, so a dark page never flashes white
(d => { let t; try { t = localStorage.getItem('theme'); } catch { } if (t === 'dark') d.dataset.theme = 'dark'; })(document.documentElement);
