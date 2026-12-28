// mostra o número da versão mais nova; sem internet ou sem resposta, o texto do HTML continua valendo
fetch('https://api.github.com/repos/JoaomFranklin/Mousero/releases/latest').then(r => r.ok ? r.json() : null).then(v => {
  if (v && /^v[\d.]+$/.test(v.tag_name)) for (const e of document.querySelectorAll('[data-versao]')) e.textContent = v.tag_name.slice(1);
}).catch(() => {});
