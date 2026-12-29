(() => {
  const caixa = document.querySelector('.filtro'), campo = caixa.querySelector('input'), aviso = caixa.querySelector('p');
  const limpo = t => t.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
  const secoes = [...document.querySelectorAll('section')].filter(s => s.querySelector('dl'));
  const itens = secoes.flatMap(s => [...s.querySelectorAll('dt')].flatMap(dt => [...dt.nextElementSibling.querySelectorAll('li')].map(li => ({ li, texto: limpo([s.id, dt.textContent, li.textContent].join(' ')) }))));
  const filtrar = () => {
    const palavras = limpo(campo.value).split(/\s+/).filter(Boolean);
    let n = 0;
    for (const { li, texto } of itens) if (!(li.hidden = !palavras.every(p => texto.includes(p)))) n++;
    for (const s of secoes) {
      for (const dt of s.querySelectorAll('dt')) dt.hidden = dt.nextElementSibling.hidden = !dt.nextElementSibling.querySelector('li:not([hidden])');
      s.hidden = !s.querySelector('li:not([hidden])');
    }
    aviso.textContent = !palavras.length ? '' : n > 1 ? n + ' macros encontradas.' : n ? '1 macro encontrada.' : 'Nenhuma macro encontrada. Tente o nome do programa ou uma palavra mais curta.';
  };
  campo.addEventListener('input', filtrar);
  // um link para uma seção escondida pelo filtro não levaria a lugar nenhum
  document.querySelector('.jump').addEventListener('click', () => { campo.value = ''; filtrar(); });
  caixa.hidden = false;
  filtrar(); // o navegador pode devolver o texto ao voltar para a página
})();
