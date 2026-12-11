import { mountToolEditor } from './tools-ui.js';
// Casillas Code: configurador de setup no celular. O SVG é uma projeção ilustrativa, não geometria de colisão.
// Estilo da tela larga (1000 px ou mais). Os blocos têm estilo inline, por isso o !important.
function ensureSetupStyle() {
  if (document.getElementById('sx-style')) return;
  const st = document.createElement('style'); st.id = 'sx-style';
  st.textContent = [
    '@media (min-width:1000px){',
    '.sx-root.sx-wide{display:flex!important;flex-direction:column;padding:20px 28px 0!important}',
    '.sx-wide>h2,.sx-wide>p,.sx-body,.sx-footer>*{width:100%;max-width:1100px;margin-left:auto!important;margin-right:auto!important;box-sizing:border-box}',
    '.sx-body{display:grid;grid-template-columns:minmax(0,5fr) minmax(0,6fr);gap:22px;align-items:start;flex:1 0 auto;padding-bottom:16px}',
    '.sx-left{position:sticky;top:0;max-height:calc(100vh - 170px);overflow-y:auto;overscroll-behavior:contain;display:flex;flex-direction:column;gap:12px}',
    '.sx-left>section{margin:0!important}',
    '.sx-left svg{max-height:none!important}',
    '.sx-wide .sx-fields{display:grid!important;grid-template-columns:repeat(2,minmax(0,1fr));gap:6px 18px!important}',
    '.sx-wide .sx-fields>label{grid-template-columns:minmax(0,1fr) minmax(88px,100px)!important;gap:8px!important}',
    '.sx-wide .sx-fields .sx-wide-row,.sx-wide .sx-info{grid-column:1/-1}',
    '.sx-tool>div{display:grid!important;grid-template-columns:minmax(0,4fr) minmax(0,7fr);gap:10px 16px!important}',
    '.sx-tool>div>*{grid-column:1/-1}',
    '.sx-tool>div>svg{grid-column:1;grid-row:4;align-self:start}',
    '.sx-tool>div>div:last-child{grid-column:2;grid-row:4}',
    '.sx-tool>div>div:last-child>label{grid-template-columns:minmax(0,1fr) minmax(0,1.7fr)!important;gap:8px!important}',
    '.sx-tool>div>div:last-child>label:first-child{grid-template-columns:minmax(0,1fr)!important;gap:4px!important}',
    '.sx-footer{position:sticky;bottom:0;z-index:2;background:#0d1117;border-top:1px solid #303d4b;margin:0 -28px;padding:10px 28px 14px}',
    '.sx-footer button{flex:none!important;min-width:190px}',
    '.sx-footer>div:last-child{justify-content:flex-end}',
    '}',
  ].join('');
  document.head.append(st);
}
export function openSetup(json, hasMyTools, contextJson) {
  return new Promise(resolve => {
    let data;
    try { data = JSON.parse(json); } catch { resolve(null); return; }
    // WEB-01: máquina do programa e o bruto do comentário BRUTO (para sugerir e comparar)
    let ctx = {};
    try { ctx = contextJson ? JSON.parse(contextJson) : {}; } catch { ctx = {}; }
    const lathe = ctx.machine === 'torno';
    // Formato 2 do setup: o bruto vem sempre preenchido (sugestão quando não informado).
    // Prisma: (X, Y) é o canto; redondo e tubo: (X, Y) é o centro; Z é o fundo.
    const stock = data.Stock;
    if (!stock) { resolve(null); return; }
    const round0 = Number(stock.Kind) !== 0;
    // Posição do conjunto no programa: centro do bruto em XY e topo em Z
    // Cilindro deitado (Axis 1 = X, 2 = Y): o campo do eixo é o começo e os outros dois são o centro; aqui a origem é o centro da barra
    // Torno: barra redonda (ou tubo) no eixo Z, centro no eixo; prisma não serve
    if (lathe) { if (![0,1,2,3].includes(Number(stock.Kind))) stock.Kind = 1; stock.X = 0; stock.Y = 0; }
    let axis = lathe ? 0 : round0 ? Number(stock.Axis ?? 0) : 0;
    if (lathe) stock.Axis = 0;
    const origin = {
      X: lathe ? 0 : round0 ? +stock.X + (axis === 1 || axis === 3 ? (+stock.Height) / 2 : 0) : +stock.X + (+stock.Width) / 2,
      Y: lathe ? 0 : round0 ? +stock.Y + (axis === 2 ? (+stock.Height) / 2 : 0) : +stock.Y + (+stock.Depth) / 2,
      Z: axis === 0 ? +stock.Z + (+stock.Height) : +stock.Z
    };
    const old = data.Fixtures?.[0];
    const fixture = old ? {...old} : {Kind:0,Name:'',X:0,Y:0,Z:-30,Width:150,Depth:110,Height:30,JawOpening:60,JawThickness:12,Rotation:0};
    const root = document.createElement('div'); root.className = 'sx-root';
    root.style.cssText = 'position:fixed;inset:0;z-index:10030;background:#0d1117;color:#e6edf3;overflow-y:auto;overscroll-behavior:contain;font:15px system-ui,sans-serif;padding:14px 14px 50px;box-sizing:border-box';
    const heading = document.createElement('h2'); heading.textContent='Setup de Usinagem'; heading.style.margin='0 0 10px';
    const subtitle = document.createElement('p'); subtitle.textContent=lathe?'Torno: barra (ou tubo) no eixo Z, presa na placa. A imagem muda antes de salvar.':'Configure o bruto e a fixação. A imagem muda antes de salvar.';subtitle.style.cssText='color:#9baab9;font-size:13px;margin:0 0 14px';
    const preview = document.createElement('section');
    preview.style.cssText='position:relative;background:#121d29;border:1px solid #30445a;border-radius:10px;padding:8px;margin-bottom:12px';
    const svg = document.createElementNS('http://www.w3.org/2000/svg','svg');
    svg.setAttribute('viewBox','0 0 360 225');svg.style.cssText='width:100%;height:auto;max-height:180px;display:block';
    const note=document.createElement('div');note.style.cssText='color:#8dbbd0;font:12px monospace;line-height:1.6';
    const dimensionCard=document.createElement('section');
    dimensionCard.style.cssText='background:#101b26;border:1px solid #30445a;border-radius:10px;padding:12px;margin:0 0 12px';
    const dimensionTitle=document.createElement('strong');dimensionTitle.textContent='Referência dimensional · mm';
    const dimensionHelp=document.createElement('p');dimensionHelp.textContent='Toque em uma cota para editar a medida. Planta e elevação atualizam com os campos.';dimensionHelp.style.cssText='color:#9baab9;font-size:12px;line-height:1.5';
    const dimensionSvg=document.createElementNS('http://www.w3.org/2000/svg','svg');
    dimensionSvg.setAttribute('viewBox','0 0 360 320');dimensionSvg.style.cssText='width:100%;max-height:350px;display:block;touch-action:manipulation';
    dimensionCard.append(dimensionTitle,dimensionHelp,dimensionSvg);
    preview.append(svg,note);
    const form=document.createElement('form');form.style.cssText='display:flex;flex-direction:column;gap:12px';
    const section=(title)=>{const fieldset=document.createElement('fieldset');fieldset.style.cssText='border:1px solid #303d4b;border-radius:9px;padding:12px;margin:0;display:flex;flex-direction:column;gap:9px';const legend=document.createElement('legend');legend.textContent=title;legend.style.cssText='color:#f0883e;font-weight:700;padding:0 5px';fieldset.append(legend);form.append(fieldset);return fieldset;};
    const select=(parent,label,items,value,onChange)=>{const row=document.createElement('label');row.style.cssText='display:flex;flex-direction:column;gap:5px;color:#aab7c6';row.textContent=label;const el=document.createElement('select');el.style.cssText='width:100%;box-sizing:border-box;background:#161b22;color:white;border:1px solid #4a5665;border-radius:7px;min-height:44px;padding:8px;font-size:16px';items.forEach((item,i)=>{const opt=document.createElement('option');opt.value=String(i);opt.textContent=item;el.append(opt)});el.value=String(value);el.addEventListener('change',()=>{onChange(+el.value);renderFields();draw()});row.append(el);parent.append(row);return el;};
    const field=(parent,label,obj,key,positive=false)=>{const row=document.createElement('label');row.style.cssText='display:grid;grid-template-columns:minmax(0,1fr) minmax(115px,1fr);align-items:center;gap:12px;min-height:46px';const text=document.createElement('span');text.textContent=label;const input=document.createElement('input');input.type='number';input.dataset.setupKey=key;input.inputMode='decimal';input.step='any';input.required=true;input.value=String(obj[key]??0);input.style.cssText='min-width:0;width:100%;box-sizing:border-box;background:#161b22;color:white;border:1px solid #4a5665;border-radius:7px;min-height:44px;padding:8px;font-size:17px';input.addEventListener('input',()=>{obj[key]=input.value===''?NaN:Number(input.value);draw()});if(positive)input.min='0.001';row.append(text,input);parent.append(row);return input;};
    // Campo opcional: vazio fica ausente (nada suposto)
    const optionalField=(parent,label,obj,key,hint)=>{const input=field(parent,label,obj,key,true);input.required=false;input.placeholder=hint||'';input.value=obj[key]==null?'':String(obj[key]);input.addEventListener('input',()=>{if(input.value==='')delete obj[key];});return input;};
    const stockBox=section('01 · Bruto');
    let stockKind=Number(stock.Kind??0);
    // Torno: ordem na tela → tipo do modelo (1 redonda, 2 tubo, 0 quadrada/retangular, 3 sextavada)
    const LK=[1,2,0,3];
    const kindSel=lathe?select(stockBox,'Tipo de bruto',['Barra redonda','Tubo','Barra quadrada ou retangular','Barra sextavada'],Math.max(0,LK.indexOf(stockKind)),v=>{stockKind=LK[v];stock.Kind=stockKind})
      :select(stockBox,'Tipo de bruto',['Prisma retangular','Redondo maciço','Tubo','Sextavado (em pé)'],stockKind,v=>{stockKind=v;stock.Kind=v;if(v===3){axis=0;stock.Axis=0;}});
    // WEB-02: com comentário BRUTO no programa, a simulação segue o programa ("Do programa"); "Outro bruto" é troca de propósito
    const programBox=document.createElement('div');programBox.style.cssText='display:flex;flex-direction:column;gap:6px';stockBox.insertBefore(programBox,stockBox.children[1]);
    let followProgram=!!ctx.programStock&&stock.OverridesProgram!==true;
    const programText=document.createElement('p');programText.style.cssText='margin:0;font-size:13px;line-height:1.4';
    function applyProgram(){const q=ctx.programStock;if(!q)return;Object.assign(stock,{Kind:q.Kind,Diameter:q.Diameter,InnerDiameter:q.InnerDiameter??stock.InnerDiameter,Height:q.Height,Width:q.Width,Depth:q.Depth,Axis:0,X:q.X,Y:q.Y,Z:q.Z});stockKind=Number(q.Kind);axis=0;
      origin.X=lathe?0:stockKind===0?+q.X+(+q.Width)/2:+q.X;origin.Y=lathe?0:stockKind===0?+q.Y+(+q.Depth)/2:+q.Y;origin.Z=+q.Z+(+q.Height);
      kindSel.value=String(lathe?Math.max(0,LK.indexOf(stockKind)):stockKind);}
    function lockProgram(){for(const el of [...stockFields.querySelectorAll('input,select'),...originFields.querySelectorAll('input,select')]){el.disabled=followProgram;el.style.opacity=followProgram?'.55':'';}
      kindSel.disabled=followProgram;kindSel.style.opacity=followProgram?'.55':'';}
    function renderProgram(){if(!ctx.programStock)return;
      programText.style.color=followProgram?'#7ee2a8':'#ffb86b';
      programText.textContent=followProgram?'A simulação usa o bruto do programa (BRUTO '+ctx.programStockText+'), na posição do zero do programa. Para trocar, escolha "Outro bruto".'
        :'Outro bruto: a simulação não segue o comentário do programa (BRUTO '+ctx.programStockText+') e mostra um aviso fixo.';
      lockProgram();}
    if(ctx.programStock){
      if(followProgram)applyProgram();
      select(programBox,'Origem do bruto',['Do programa (BRUTO '+ctx.programStockText+')','Outro bruto'],followProgram?0:1,v=>{followProgram=v===0;if(followProgram)applyProgram();});
      programBox.append(programText);}
    const stockFields=document.createElement('div');stockFields.className='sx-fields';stockFields.style.cssText='display:flex;flex-direction:column;gap:8px';stockBox.append(stockFields);
    const fixtureBox=section('02 · Fixação');
    let fixKind=old ? Number(old.Kind)+1 : 0;
    if(lathe){if(fixKind!==0&&fixKind!==3)fixKind=3;select(fixtureBox,'Dispositivo',['Sem fixação','Placa de três castanhas'],fixKind===3?1:0,v=>{fixKind=v?3:0});}
    else select(fixtureBox,'Dispositivo',['Sem fixação','Morsa','Grampo','Placa de três castanhas'],fixKind,v=>{fixKind=v});
    const fixFields=document.createElement('div');fixFields.className='sx-fields';fixFields.style.cssText='display:flex;flex-direction:column;gap:8px';fixtureBox.append(fixFields);
    const originBox=section('03 · Posição no programa');
    const info=document.createElement('p');info.className='sx-info';info.textContent=lathe?'X0 é o centro da barra. Informe onde fica a face do bruto em Z (zero na face = 0; com sobra para facear, por exemplo 1).':'Coordenadas do programa (zero de peça = 0). O bruto e a fixação compartilham o mesmo centro XY.';info.style.cssText='color:#9baab9;font-size:12px;margin:0';originBox.append(info);
    const originFields=document.createElement('div');originFields.className='sx-fields';originFields.style.cssText='display:flex;flex-direction:column;gap:8px';originBox.append(originFields);
    const toolBox=section('04 · Ferramenta');toolBox.className='sx-tool';
    const toolEditor = mountToolEditor(toolBox, data, lathe ? (ctx.programInserts || {}) : {}, {tools: ctx.programTools || [], info: ctx.programToolInfo || {}});
    // Minhas ferramentas: guardadas neste aparelho; todo programa sem setup salvo começa com elas.
    const mineRow=document.createElement('label');mineRow.style.cssText='display:flex;gap:10px;align-items:center;min-height:44px;color:#e6edf3;font-size:14px';
    const mineBox=document.createElement('input');mineBox.type='checkbox';mineBox.style.cssText='width:22px;height:22px;flex:none';
    mineRow.append(mineBox,document.createTextNode(hasMyTools?'Trocar minhas ferramentas por esta lista ao salvar':'Guardar esta lista como minhas ferramentas ao salvar'));
    const mineHint=document.createElement('p');mineHint.style.cssText='color:#9baab9;font-size:12px;margin:0';
    mineHint.textContent='Minhas ferramentas: todo programa novo (sem setup salvo) começa com essa lista. Fica só neste navegador.';
    // SETUP-PROGRAMA-01: escreve BRUTO e FERRAMENTA no começo do programa (o Desfazer do editor volta)
    const headRow=document.createElement('label');headRow.style.cssText='display:flex;gap:10px;align-items:center;min-height:44px;color:#e6edf3;font-size:14px';
    const headBox=document.createElement('input');headBox.type='checkbox';headBox.style.cssText='width:22px;height:22px;flex:none';
    headRow.append(headBox,document.createTextNode('Escrever bruto e ferramentas no início do programa ao salvar'));
    const headHint=document.createElement('p');headHint.style.cssText='color:#9baab9;font-size:12px;margin:0';
    headHint.textContent='Entram linhas de comentário (BRUTO … e FERRAMENTA T…) logo depois do número do programa; se já existirem, são trocadas. O Desfazer do editor volta atrás.';
    toolBox.append(mineRow,mineHint,headRow,headHint);
    fixtureBox.after(dimensionCard);
    const error=document.createElement('div');error.style.cssText='color:#ff9a83;font-size:13px';
    const actions=document.createElement('div');actions.style.cssText='display:flex;gap:10px';
    const button=(label,color)=>{const el=document.createElement('button');el.type='button';el.textContent=label;el.style.cssText='flex:1;min-height:48px;border:1px solid #4a5665;border-radius:8px;background:'+color+';color:white;font-weight:700;font-size:15px';actions.append(el);return el;};
    const cancel=button('Cancelar','#30363d'),save=button('Salvar setup','#b45b1f');
    form.append(error,actions);root.append(heading,subtitle,preview,form);document.body.append(root);
    // Computador (1000 px ou mais): duas colunas (montagem e referência dimensional à esquerda, formulário à direita)
    // e Cancelar/Salvar presos no rodapé. Celular e telas médias ficam como antes: só reordena os mesmos elementos.
    ensureSetupStyle();
    const wideMq=window.matchMedia('(min-width:1000px)');
    const wideBody=document.createElement('div');wideBody.className='sx-body';
    const leftCol=document.createElement('div');leftCol.className='sx-left';
    const rightCol=document.createElement('div');rightCol.className='sx-right';
    const footer=document.createElement('div');footer.className='sx-footer';
    wideBody.append(leftCol,rightCol);
    function layoutSetup(){
      if(wideMq.matches){
        leftCol.append(preview,dimensionCard);rightCol.append(form);footer.append(error,actions);
        root.append(wideBody,footer);root.classList.add('sx-wide');
      }else{
        root.classList.remove('sx-wide');wideBody.remove();footer.remove();
        fixtureBox.after(dimensionCard);form.append(error,actions);root.append(preview,form);
      }
    }
    if(wideMq.matches)layoutSetup();
    wideMq.addEventListener('change',layoutSetup);
    const close=value=>{wideMq.removeEventListener('change',layoutSetup);root.remove();resolve(value)};
    cancel.addEventListener('click',()=>close(null));
    function renderFields(){
      stockFields.replaceChildren();fixFields.replaceChildren();originFields.replaceChildren();
      if(stockKind!==0&&axis===3){const hint=document.createElement('p');hint.textContent='Automático: o cilindro segue o eixo rotativo da mesa do perfil de máquina (A → ao longo de X, B → ao longo de Y), com o centro no pivô do perfil. Y e Z abaixo só valem se não houver perfil.';hint.style.cssText='color:#9baab9;font-size:12px;margin:0';originFields.append(hint);}
      if(lathe){
        field(originFields,'Z da face do bruto (mm)',origin,'Z');
        if(stockKind===0){field(stockFields,'Largura (mm)',stock,'Width',true);field(stockFields,'Altura (mm)',stock,'Depth',true);}
        else if(stockKind===3)field(stockFields,'Medida entre faces, chave (mm)',stock,'Width',true);
        else{field(stockFields,'Diâmetro (mm)',stock,'Diameter',true);if(stockKind===2)field(stockFields,'Diâmetro interno (mm)',stock,'InnerDiameter',true);}
        field(stockFields,'Comprimento (mm)',stock,'Height',true);
        if(fixKind===3){for(const [l,k] of [['Diâmetro da placa (mm)','Width'],['Espessura da placa (mm)','Height'],['Abertura das castanhas (mm)','JawOpening'],['Largura da castanha (mm)','JawThickness']])field(fixFields,l,fixture,k,true);
          // WEB-SETUP-TORNO-01: quanto da barra fica dentro das castanhas (o resto é o balanço)
          optionalField(fixFields,'Comprimento preso na placa (mm)',fixture,'GripLength','vazio = estimado');}
        renderProgram();draw();return;
      }
      const lying=stockKind!==0&&axis!==0;
      if(lying){field(originFields,'Centro do bruto X (mm)',origin,'X');field(originFields,'Centro do bruto Y (mm)',origin,'Y');field(originFields,'Centro do bruto Z (mm)',origin,'Z');}
      else{field(originFields,'Centro do bruto X (mm)',origin,'X');field(originFields,'Centro do bruto Y (mm)',origin,'Y');field(originFields,'Topo do bruto Z (mm)',origin,'Z');}
      if(stockKind===0){field(stockFields,'Comprimento X (mm)',stock,'Width',true);field(stockFields,'Largura Y (mm)',stock,'Depth',true);field(stockFields,'Espessura Z (mm)',stock,'Height',true);}
      else if(stockKind===3){field(stockFields,'Medida entre faces, chave (mm)',stock,'Width',true);field(stockFields,'Altura (mm)',stock,'Height',true);}
      else {select(stockFields,'Eixo do cilindro',['Z (em pé)','X (deitado)','Y (deitado)','Automático (eixo da máquina)'],axis,v=>{const was=axis;axis=v;stock.Axis=v;const r=(+stock.Diameter||0)/2;if(was===0&&v!==0)origin.Z-=r;else if(was!==0&&v===0)origin.Z+=r;});field(stockFields,'Diâmetro externo (mm)',stock,'Diameter',true);if(stockKind===2)field(stockFields,'Diâmetro interno (mm)',stock,'InnerDiameter',true);field(stockFields,stockKind===1&&axis===0?'Altura (mm)':'Comprimento (mm)',stock,'Height',true);}
      if(fixKind===1){for(const [l,k] of [['Comprimento da base (mm)','Width'],['Largura da base (mm)','Depth'],['Altura da base (mm)','Height'],['Abertura entre mordentes (mm)','JawOpening'],['Espessura dos mordentes (mm)','JawThickness'],['Rotação Z (graus)','Rotation']])field(fixFields,l,fixture,k,k!=='Rotation');}
      else if(fixKind===2){for(const [l,k] of [['Comprimento do apoio (mm)','Width'],['Largura do apoio (mm)','Depth'],['Altura do apoio (mm)','Height'],['Espessura do grampo (mm)','JawThickness'],['Rotação Z (graus)','Rotation']])field(fixFields,l,fixture,k,k!=='Rotation');}
      else if(fixKind===3){for(const [l,k] of [['Diâmetro do corpo (mm)','Width'],['Altura do corpo (mm)','Height'],['Abertura das castanhas (mm)','JawOpening'],['Largura da castanha (mm)','JawThickness'],['Rotação das castanhas (graus)','Rotation']])field(fixFields,l,fixture,k,k!=='Rotation');}
      draw();
    }
    const fmt=n=>Number.isFinite(+n)?(+n).toLocaleString('pt-BR',{maximumFractionDigits:2}):'—';
    function drawDimensions(){
      const isPrism=stockKind===0, isChuck=fixKind===3, isHex=stockKind===3;
      const w=isPrism?+stock.Width:isHex?(+stock.Width)*2/Math.sqrt(3):+stock.Diameter, depth=isPrism?+stock.Depth:isHex?+stock.Width:+stock.Diameter;
      const h=+stock.Height, fw=+fixture.Width, fd=isChuck?fw:+fixture.Depth;
      const maxW=Math.max(w||1,fixKind?fw:0),maxD=Math.max(depth||1,fixKind?fd:0);
      const scale=Math.min(1.25,230/Math.max(maxW,maxD,1));
      const x=180,y=103,ww=Math.max(4,w*scale),dd=Math.max(4,depth*scale);
      const fww=Math.max(4,fw*scale),fdd=Math.max(4,fd*scale);
      const rect=(a,b,c,e,fill,stroke)=>'<rect x="'+a+'" y="'+b+'" width="'+c+'" height="'+e+'" fill="'+fill+'" stroke="'+stroke+'"/>';
      const circle=(a,b,r,fill,stroke)=>'<circle cx="'+a+'" cy="'+b+'" r="'+r+'" fill="'+fill+'" stroke="'+stroke+'"/>';
      let s='<rect width="360" height="320" fill="#101b26"/><text x="12" y="18" fill="#9baab9" font-size="11">'+(lathe?'FACE DA BARRA · Ø':'PLANTA · X / Y')+'</text>';
      if(fixKind){
        if(isChuck)s+=circle(x,y,fww/2,'#526879','#b3c2cf');
        else s+=rect(x-fww/2,y-fdd/2,fww,fdd,'#526879','#b3c2cf');
      }
      s+=isPrism?rect(x-ww/2,y-dd/2,ww,dd,'#277d89','#73c9e8'):isHex?'<polygon points="'+[0,1,2,3,4,5].map(k=>{const a=k*Math.PI/3;return (x+Math.cos(a)*ww/2)+','+(y+Math.sin(a)*ww/2);}).join(' ')+'" fill="#277d89" stroke="#73c9e8"/>':circle(x,y,ww/2,'#277d89','#73c9e8');
      if(stockKind===2)s+=circle(x,y,Math.max(1,+stock.InnerDiameter*scale/2),'#101b26','#73c9e8');
      if(fixKind===1){
        const gap=Math.min(fdd*.85,Math.max(2,+fixture.JawOpening*scale));
        const t=Math.max(3,+fixture.JawThickness*scale);
        s+=rect(x-fww/2,y-gap/2-t,fww,t,'#a4b2bd','#e1e8ed')+rect(x-fww/2,y+gap/2,fww,t,'#a4b2bd','#e1e8ed');
      }
      if(isChuck){
        for(let i=0;i<3;i++){const a=(i*120+(+fixture.Rotation||0))*Math.PI/180;const r=Math.min(fww*.42,Math.max(ww*.5,+fixture.JawOpening*scale*.5));s+=rect(x+Math.cos(a)*r-6,y+Math.sin(a)*r-6,12,12,'#a4b2bd','#e1e8ed');}
      }
      const dims=[];
      const dim=(letter,key,value,x1,y1,x2,y2,tx,ty)=>{
        const id='dimension-'+letter;
        s+='<g data-dim="'+letter+'" style="cursor:pointer"><path d="M'+x1+' '+y1+'L'+x2+' '+y2+'" stroke="#9cb4c5" stroke-width="1"/><circle cx="'+x1+'" cy="'+y1+'" r="2" fill="#7dd3fc"/><circle cx="'+x2+'" cy="'+y2+'" r="2" fill="#7dd3fc"/><rect x="'+(tx-28)+'" y="'+(ty-12)+'" width="68" height="19" rx="4" fill="#223446"/><text x="'+tx+'" y="'+ty+'" font-size="11" fill="#e8f3fa">'+letter+' · '+fmt(value)+'</text></g>';
        dims.push([letter,key]);
      };
      dim('A',isPrism||isHex?'Width':'Diameter',isHex?+stock.Width:w,x-ww/2,184,x+ww/2,184,142,201);
      if(isPrism)dim('B','Depth',depth,42,y-dd/2,42,y+dd/2,10,107);
      if(stockKind===2)dim('C','InnerDiameter',stock.InnerDiameter,x-+stock.InnerDiameter*scale/2,y,x+stock.InnerDiameter*scale/2,y,142,116);
      s+='<path d="M12 218H348" stroke="#30445a"/><text x="12" y="237" fill="#9baab9" font-size="11">'+(lathe?'LATERAL · COMPRIMENTO EM Z':'ELEVAÇÃO · X / Z')+'</text>';
      if(lathe){
        // Barra deitada: comprimento D na horizontal, diâmetro na vertical, face à direita
        const L=Math.min(250,Math.max(20,h*Math.min(scale,250/Math.max(h,1)))),Hh=Math.min(46,Math.max(8,ww*.4)),x0=60,cyl=276;
        s+=rect(x0,cyl-Hh/2,L,Hh,'#277d89','#73c9e8')+'<path d="M40 '+cyl+'H'+(x0+L+20)+'" stroke="#58a6ff" stroke-opacity=".55" stroke-dasharray="10 4 2 4"/>';
        dim('D','Height',h,x0,cyl+Hh/2+8,x0+L,cyl+Hh/2+8,x0+L/2-20,cyl+Hh/2+24);
      }else{
      const frontW=Math.min(240,ww),frontH=Math.min(55,Math.max(5,h*scale*.55));
      const z=295;
      if(fixKind)s+=rect(x-fww/2,z, fww,Math.min(18,Math.max(5,+fixture.Height*scale*.3)),'#526879','#b3c2cf');
      s+=rect(x-frontW/2,z-frontH,frontW,frontH,'#277d89','#73c9e8');
      dim('D','Height',h,315,z-frontH,315,z,280,z-frontH/2);
      if(fixKind)dim('E','fixture.Width',fw,x-fww/2,254,x+fww/2,254,143,250);
      }
      dimensionSvg.innerHTML=s;
      dimensionSvg.querySelectorAll('[data-dim]').forEach(g=>g.addEventListener('click',()=>{
        const pair=dims.find(v=>v[0]===g.getAttribute('data-dim'));if(!pair)return;
        const key=pair[1], container=key.startsWith('fixture.')?fixFields:stockFields;
        const property=key.replace('fixture.','');
        const inputs=[...container.querySelectorAll('input')];
        const target=inputs.find(el=>el.dataset.setupKey===property);
        if(target){target.focus();target.select();target.scrollIntoView({behavior:'smooth',block:'center'});}
      }));
    }
    // WEB-SETUP-TORNO-01: torno visto de lado, barra deitada no eixo Z, placa à esquerda, face e Z0 à direita, X para cima
    function latheMontage(kind,fix,diameter,length){
      const chuckD=fix===3?Math.max(diameter,+fixture.Width||diameter*2):0, chuckL=fix===3?Math.max(1,+fixture.Height||diameter*.6):0;
      const faceZ=Number.isFinite(+origin.Z)?+origin.Z:0, over=Math.max(0,faceZ);
      const scale=Math.min(3,250/Math.max(1,length+chuckL*.6+over+10),130/Math.max(1,chuckD,diameter));
      const cy=104, zx=z=>300-(over-z)*scale; // Z0 perto da direita; face em faceZ
      const face=zx(faceZ), back=face-length*scale, r=diameter*scale/2;
      const rect=(x,y,w,h,fill,stroke)=>'<rect x="'+x+'" y="'+y+'" width="'+Math.max(0,w)+'" height="'+Math.max(0,h)+'" fill="'+fill+'" stroke="'+stroke+'" stroke-width="1.5"/>';
      let o='<rect width="360" height="225" fill="#121d29"/>';
      // Placa: corpo atrás do fim da barra; as castanhas saem da face e prendem o comprimento preso
      const held=+fixture.GripLength>0&&+fixture.GripLength<length?+fixture.GripLength:null;
      const grip=held!=null?held*scale:Math.min(length*scale*.35,Math.max(8,(+fixture.JawThickness||12)*scale*1.2));
      if(fix===3){const R=chuckD*scale/2,L=Math.max(10,chuckL*scale*.6);o+=rect(back-L,cy-R,L,R*2,'#526879','#a9b7c6')+'<path d="M'+(back-L*.65)+' '+(cy-R)+'v'+(R*2)+'" stroke="#3a4d5c"/>';}
      // Barra: corpo, brilho em cima, sextavado com as arestas, tubo com o furo tracejado
      const half=kind===0?Math.max(+stock.Width||0,+stock.Depth||0)*scale/2:kind===3?(+stock.Width||diameter)*scale/2:r;
      o+=rect(back,cy-half,face-back,half*2,'#216a68','#78d4c7');
      o+=rect(back+1,cy-half+1,face-back-2,half*.45,'#2b8278','none');
      if(kind===3)o+='<path d="M'+back+' '+(cy-half/2)+'H'+face+'M'+back+' '+(cy+half/2)+'H'+face+'" stroke="#78d4c7" stroke-opacity=".6"/>';
      if(kind===2){const ri=Math.min(.95,Math.max(0,(+stock.InnerDiameter||0)/Math.max(diameter,1)))*half;o+='<path d="M'+back+' '+(cy-ri)+'H'+face+'M'+back+' '+(cy+ri)+'H'+face+'" stroke="#9fe7dc" stroke-dasharray="5 4"/>';}
      if(fix===3){const jw=Math.max(6,grip),jh=Math.max(6,Math.min(26,(chuckD-diameter)*scale/2));o+=rect(back,cy-half-jh,jw,jh,'#a4b2bd','#d4dce3')+rect(back,cy+half,jw,jh,'#a4b2bd','#d4dce3');
        if(held!=null){const yb=Math.min(196,cy+half+jh+14),mid=back+grip;
          o+='<path d="M'+back+' '+yb+'H'+mid+'M'+back+' '+(yb-4)+'v8M'+mid+' '+(yb-4)+'v8" stroke="#d4dce3"/><text x="'+(back+2)+'" y="'+(yb+13)+'" fill="#d4dce3" font-size="10">preso '+fmt(held)+'</text>';
          o+='<path d="M'+mid+' '+yb+'H'+face+'M'+face+' '+(yb-4)+'v8" stroke="#9fe7dc"/><text x="'+(mid+4)+'" y="'+(yb-5)+'" fill="#9fe7dc" font-size="10">balanço '+fmt(length-held)+'</text>';}}
      // Linha de centro (eixo Z) e Z0
      o+='<path d="M14 '+cy+'H346" stroke="#58a6ff" stroke-opacity=".55" stroke-dasharray="10 4 2 4"/>';
      const z0=zx(0);o+='<path d="M'+z0+' 22V186" stroke="#f0883e" stroke-dasharray="4 4"/><text x="'+(z0+4)+'" y="32" fill="#f0883e" font-size="11">Z0</text>';
      if(Math.abs(face-z0)>2)o+='<text x="'+(face+4)+'" y="'+(cy-half-6)+'" fill="#9fe7dc" font-size="10">face</text>';
      // Eixos do torno: Z para a direita (sai da placa), X para cima (diâmetro)
      o+='<path d="M22 200h35m-35 0v-31" stroke="#58a6ff" stroke-width="2"/><text x="62" y="204" fill="#58a6ff" font-size="11">Z</text><text x="14" y="163" fill="#58a6ff" font-size="11">X</text><text x="12" y="17" fill="#c9d1d9" font-size="12">Montagem ilustrativa · torno</text>';
      return o;
    }
    function draw(){
      const kind=stockKind, fix=fixKind;
      const sw=kind===0?Math.max(1,+stock.Width||1):kind===3?Math.max(1,(+stock.Width||1)*2/Math.sqrt(3)):Math.max(1,+stock.Diameter||1);
      const sd=kind===0?Math.max(1,+stock.Depth||1):sw;
      const sh=Math.max(1,+stock.Height||1);
      const fw=fix===0?0:Math.max(1,+fixture.Width||1);
      const fd=fix===0?0:fix===3?fw:Math.max(1,+fixture.Depth||1);
      const scale=Math.min(1.15,210/Math.max(sw,sd,fw,fd,1));
      const sx=sw*scale,sy=sd*scale,fx=fw*scale,fy=fd*scale;
      const cx=180,cy=122,base=157;
      const ell=(x,y,rx,ry,fill,stroke)=>'<ellipse cx="'+x+'" cy="'+y+'" rx="'+rx+'" ry="'+ry+'" fill="'+fill+'" stroke="'+stroke+'" stroke-width="1.5"/>';
      const rect=(x,y,w,h,fill,stroke)=>'<rect x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" fill="'+fill+'" stroke="'+stroke+'" stroke-width="1.5"/>';
      let parts='<rect width="360" height="225" fill="#121d29"/><path d="M15 196H345 M180 20V205" stroke="#243849" stroke-dasharray="3 6"/>';
      if(lathe){svg.innerHTML=latheMontage(kind,fix,sw,sh);finishDraw(kind,fix);return;}
      if(fix===1){parts+=rect(cx-fx/2,base-6,fx,Math.max(9,fixture.Height*scale*.4),'#526879','#a9b7c6');const jaw=Math.max(3,Math.min(22,+fixture.JawThickness*scale));const gap=Math.max(3,Math.min(Math.max(3,fy-jaw*2),Math.max(5,+fixture.JawOpening*scale)));const jy=base-14;parts+=rect(cx-gap/2-jaw,jy-14,jaw,29,'#91a2b0','#c2ccd6')+rect(cx+gap/2,jy-14,jaw,29,'#91a2b0','#c2ccd6');}
      if(fix===2){parts+=rect(cx-fx/2,base,fx,Math.max(7,fixture.Height*scale*.4),'#526879','#a9b7c6');parts+=rect(cx-fx*.25,base-18,fx*.5,Math.max(5,fixture.JawThickness*scale*.35),'#91a2b0','#c2ccd6');}
      if(fix===3){const r=fx/2;parts+=ell(cx,base+Math.max(6,fixture.Height*scale*.2),r,r*.48,'#3a4d5c','#a9b7c6');parts+=ell(cx,base,r,r*.48,'#526879','#a9b7c6');parts+=ell(cx,base,r*.65,r*.3,'#213a4a','#a9b7c6');}
      // O bruto apoia na face da fixação; as três castanhas são desenhadas por cima dele.
      const topY=base-18-Math.min(45,sh*scale*.35);
      const stockBottom=topY+Math.max(8,sh*scale*.35);
      if(kind===0){const x=cx-sx/2,y=topY-sy*.2;parts+=rect(x,y,sx,Math.max(6,sy*.4),'#27776e','#78d4c7');parts+=rect(x,y+Math.max(6,sy*.4),sx,Math.max(6,sh*scale*.35),'#17525a','#78d4c7');}
      else {const r=sx/2,ry=r*.48;parts+=ell(cx,topY+Math.max(8,sh*scale*.35),r,ry,'#17525a','#78d4c7');parts+=rect(cx-r,topY,r*2,Math.max(8,sh*scale*.35),'#216a68','#78d4c7');parts+=ell(cx,topY,r,ry,'#2b8278','#78d4c7');if(kind===2){const inner=Math.min(.95,Math.max(0,(+stock.InnerDiameter||0)/sw));parts+=ell(cx,topY,r*inner,ry*inner,'#121d29','#78d4c7');}}
      if(fix===3){const r=fx/2;const contact=(kind===0?Math.max(sw,sy):sx)/2;const jawWidth=Math.max(4,Math.min(24,(+fixture.JawThickness||10)*scale));const jawRadius=Math.max(0,Math.min(Math.max(0,r-jawWidth/2),Math.max(contact+jawWidth/2,(+fixture.JawOpening||0)*scale/2)));for(let i=0;i<3;i++){const a=(i*120+(+fixture.Rotation||0))*Math.PI/180;const x=cx+Math.cos(a)*jawRadius,y=base-12+Math.sin(a)*jawRadius*.48;const jawHeight=Math.max(9,Math.min(18,sh*scale*.3));parts+=rect(x-jawWidth/2,y-jawHeight/2,jawWidth,jawHeight,'#a4b2bd','#d4dce3');parts+='<path d="M'+(x-jawWidth/2)+' '+(y-jawHeight/2+3)+'h'+jawWidth+'" stroke="#e6edf3" stroke-width="1"/>';}}
      parts+='<path d="M22 195h35m-35 0v-31" stroke="#58a6ff" stroke-width="2"/><text x="62" y="200" fill="#58a6ff" font-size="11">X</text><text x="14" y="158" fill="#58a6ff" font-size="11">Y</text><text x="12" y="17" fill="#c9d1d9" font-size="12">Montagem ilustrativa</text>';
      svg.innerHTML=parts;
      finishDraw(kind,fix);
    }
    function finishDraw(kind,fix){
      const stockText=kind===0?fmt(stock.Width)+' × '+fmt(stock.Depth)+' × '+fmt(stock.Height):kind===3?'chave '+fmt(stock.Width)+' × '+fmt(stock.Height):'Ø'+fmt(stock.Diameter)+(kind===2?' / Ø'+fmt(stock.InnerDiameter):'')+' × '+fmt(stock.Height);
      drawDimensions();
      note.textContent=(['Prisma','Redondo','Tubo','Sextavado'][kind])+' · '+stockText+' mm · '+(['Sem fixação','Morsa','Grampo','Placa 3 castanhas'][fix])+(lathe?' · face em Z '+fmt(origin.Z):' · centro XY compartilhado');
      if(ctx.programStock)renderProgram();
    }
    save.addEventListener('click',()=>{
      error.textContent='';
      if(!form.reportValidity())return;
      const positive=(...vals)=>vals.every(v=>Number.isFinite(v)&&v>0);
      if(!positive(stock.Height,...(stockKind===0?[stock.Width,stock.Depth]:stockKind===3?[stock.Width]:[stock.Diameter]))){error.textContent='Informe dimensões positivas do bruto.';return;}
      if(stockKind===2&&!(Number.isFinite(stock.InnerDiameter)&&stock.InnerDiameter>0&&stock.InnerDiameter<stock.Diameter)){error.textContent='O diâmetro interno deve ser menor que o externo.';return;}
      if(fixKind!==0&&!positive(fixture.Width,fixture.Height,fixture.JawThickness,...(fixKind===3?[]:[fixture.Depth]),...(fixKind===2?[]:[fixture.JawOpening]))){error.textContent='Confira as dimensões da fixação.';return;}
      if(lathe&&fixKind===3&&fixture.GripLength!=null&&!(Number.isFinite(+fixture.GripLength)&&+fixture.GripLength>0&&+fixture.GripLength<+stock.Height)){error.textContent='O comprimento preso na placa deve ser maior que zero e menor que o comprimento da barra.';return;}
      if(!lathe||fixKind!==3)delete fixture.GripLength;
      const toolError = toolEditor.validate(); if(toolError){error.textContent=toolError;return;}
      if(ctx.programStock&&!followProgram)stock.OverridesProgram=true;else delete stock.OverridesProgram;
      stock.Kind=stockKind;
      stock.Axis=stockKind===0?0:axis;
      if(lathe){origin.X=0;origin.Y=0;stock.Axis=0;axis=0;fixture.Rotation=0;}
      if(![origin.X,origin.Y,origin.Z].every(Number.isFinite)){error.textContent='Confira a posição do bruto.';return;}
      // Alinha bruto e fixação em XY pelo centro informado; o topo do bruto fica em Z informado.
      const lyingSave=stockKind!==0&&axis!==0;
      stock.X=stockKind===0?origin.X-stock.Width/2:(lyingSave&&(axis===1||axis===3)?origin.X-stock.Height/2:origin.X);
      stock.Y=stockKind===0?origin.Y-stock.Depth/2:(lyingSave&&axis===2?origin.Y-stock.Height/2:origin.Y);
      stock.Z=lyingSave?origin.Z:origin.Z-stock.Height;
      const stockBottom=lyingSave?origin.Z-stock.Diameter/2:stock.Z;
      if(fixKind!==0){fixture.Kind=fixKind-1;fixture.Depth=fixKind===3?fixture.Width:fixture.Depth;fixture.X=origin.X-fixture.Width/2;fixture.Y=origin.Y-fixture.Depth/2;fixture.Z=stockBottom-fixture.Height;data.Fixtures=[fixture];}else data.Fixtures=[];
      toolEditor.save();
      data.SaveAsMyTools=mineBox.checked;
      if(headBox.checked)data.InsertHeader=true;else delete data.InsertHeader;
      close(JSON.stringify(data));
    });
    renderFields();
  });
}
