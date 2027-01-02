// Cadastro local de até 20 ferramentas com desenho técnico dinâmico (WEB-FERR-DESENHO-01: desenho em tool-drawing.js).
import { toolSvg, checkTool, VIEWBOX, parseInsertIso, parseHolderCode, ISO_NAMES, THREAD_HOLDERS, THREAD_FIELDS, THREAD_EXT_FIELDS, THREAD_INT_FIELDS, findThreadHolder, threadHolderOf } from './tool-drawing.js';
// Os códigos de tipo (fresa, fresa-esferica...) são os do modelo do Core (ToolKind); a lista pode ficar vazia.
const KINDS=[['fresa','Fresa de topo'],['fresa-esferica','Fresa esférica'],['fresa-toroidal','Fresa toroidal'],['broca','Broca'],['macho','Macho'],['fresa-facear','Fresa de facear'],
  ['torno-externa','Torno · Desbaste externo'],['torno-interna','Torno · Barra interna'],['bedame','Torno · Bedame externo'],['bedame-interno','Torno · Bedame interno'],['rosca-externa','Torno · Rosca externa'],['rosca-interna','Torno · Rosca interna'],['bedame-face','Torno · Bedame de face']];
const LATHE=['torno-externa','torno-interna','bedame','bedame-interno','rosca-externa','rosca-interna','bedame-face'];
const PARTING=['bedame','bedame-interno','bedame-face'];
const ISO_KINDS=['torno-externa','torno-interna'];
const THREAD=['rosca-externa','rosca-interna']; // CODE-ROSCA-01: pastilha e suporte da rosca por listas
// WEB-FERR-ISO-02: listas do cadastro (formas e tamanhos de torneamento comuns; raio e ângulo do suporte usuais)
const SHAPES=['C','D','V','T','W','S','R','K'];
const SIZES={C:['09','12','16','19'],D:['07','11','15'],K:['16'],R:['10','12','16','20'],S:['09','12','15','19'],T:['11','16','22'],V:['11','16'],W:['06','08']};
const RADII=[0.2,0.4,0.8,1.2,1.6];
const KAPPAS=[[45,'S'],[63,'N'],[72.5,'V'],[75,'B/K'],[90,'A/G'],[93,'J'],[95,'L'],[107.5,'Q/H']];
const pt=v=>String(v).replace('.',',');
export function mountToolEditor(parent, data, programInserts = {}, program = {}) {
  // Valores só para completar o que veio do arquivo; ferramenta nova nasce vazia (WEB-01 S3: nada suposto)
  const defaults = () => ({Kind:'fresa',Number:1,Diameter:10,CornerRadius:0,TipAngle:118,CuttingLength:25,HolderDiameter:35,HolderLength:45,InsertWidth:3});
  // Pedido do Igor (08/12): porta-ferramenta já preenchido na ferramenta nova, com as últimas medidas salvas neste navegador
  // (a 1ª vez, BT40 com pinça ER32: Ø50 × 60). Aparece no campo e dá para trocar.
  const holder = (() => { try { const h = JSON.parse(localStorage.getItem('cc.holder') || 'null'); if (h && h.d > 0 && h.l > 0) return h; } catch {} return { d: 50, l: 60 }; })();
  const blank = n => ({Kind:'',Number:n,Diameter:NaN,CornerRadius:0,TipAngle:NaN,CuttingLength:NaN,HolderDiameter:holder.d,HolderLength:holder.l,InsertWidth:NaN});
  const tools = Array.isArray(data.Tools) ? data.Tools.map(t => ({...defaults(),...t})).slice(0,20) : [];
  let selected = 0;
  // SETUP-PROGRAMA-01: T que o programa chama e o setup não tem entram na lista, marcados "do programa".
  // Tipo e medidas só do cabeçalho FERRAMENTA; sem ele, o tipo fica para escolher (sem tipo, a ferramenta não é salva).
  const info=program.info||{}, typedTools=Array.isArray(program.tools)?program.tools:[];
  for(const key of Object.keys(info).sort((a,b)=>a-b)){
    const n=Number(key);if(tools.length>=20||tools.some(t=>t.Number===n))continue;
    const t=blank(n),from=typedTools.find(x=>x.Number===n);
    if(from){t.Kind=from.Kind;if(from.IsoCode)t.IsoCode=from.IsoCode;if(from.HolderCode)t.HolderCode=from.HolderCode;
      for(const k of String(info[key].known||'').split(',').filter(Boolean))t[k]=from[k];}
    t._fromProgram=true;if(info[key].comment)t._comment=info[key].comment;tools.push(t);
  }
  const pending=()=>tools.filter(t=>t._fromProgram&&!t.Kind);
  const ui = document.createElement('div');
  ui.style.cssText='display:flex;flex-direction:column;gap:10px';
  parent.append(ui);
  const selector=document.createElement('select');
  selector.setAttribute('aria-label','Selecionar ferramenta');
  selector.style.cssText='width:100%;min-height:46px;background:#161b22;color:#e6edf3;border:1px solid #4a5665;border-radius:7px;padding:8px;font-size:16px';
  const buttons=document.createElement('div');buttons.style.cssText='display:flex;gap:8px;flex-wrap:wrap';
  function btn(label, action) {const b=document.createElement('button');b.type='button';b.textContent=label;b.style.cssText='min-height:44px;padding:8px 12px;background:#27394a;color:white;border:1px solid #526579;border-radius:7px';b.onclick=action;buttons.append(b);return b;}
  const add=btn('+ Adicionar',()=>{if(tools.length>=20)return;let n=1;while(tools.some(t=>t.Number===n))n++;tools.push(blank(n));selected=tools.length-1;render();});
  const remove=btn('Excluir',()=>{if(!tools.length)return;tools.splice(selected,1);selected=Math.max(0,Math.min(selected,tools.length-1));render();});
  const count=document.createElement('div');count.style.cssText='font-size:12px;color:#9baab9';
  const preview=document.createElementNS('http://www.w3.org/2000/svg','svg');preview.setAttribute('viewBox',VIEWBOX);preview.setAttribute('role','img');preview.style.cssText='display:block;width:100%;height:auto;aspect-ratio:6/5;max-width:520px;margin:0 auto;background:#101b26;border:1px solid #30445a;border-radius:9px';
  const inputs={};
  const fields=document.createElement('div');fields.style.cssText='display:flex;flex-direction:column;gap:8px';
  ui.append(selector,buttons,count,preview,fields);
  selector.onchange=()=>{selected=Number(selector.value);render();};
  const numeric=(label,key,integer=false,optional=false,hint='vazio = 0,4 na simulação')=>{
    const row=document.createElement('label');row.style.cssText='display:grid;grid-template-columns:minmax(0,1fr) minmax(115px,1fr);align-items:center;gap:12px';
    const title=document.createElement('span');title.textContent=label;
    const input=document.createElement('input');input.type='number';input.inputMode='decimal';input.step=integer?'1':'any';input.min=integer?'1':'0.001';input.required=!optional;input.value=Number.isFinite(tools[selected][key])&&!(optional&&tools[selected][key]===0)?String(tools[selected][key]):'';if(optional){input.placeholder=hint;input.min='0';}
    input.style.cssText='width:100%;min-width:0;box-sizing:border-box;background:#161b22;color:white;border:1px solid #4a5665;border-radius:7px;min-height:44px;padding:8px;font-size:17px';
    input.oninput=()=>{tools[selected][key]=input.value===''?(optional?0:NaN):Number(input.value);draw();updateLabels();};
    inputs[key]=input;row.append(title,input);fields.append(row);
  };
  // WEB-FERR-ISO-01: códigos opcionais (texto); vazio = ausente. O cabeçalho do programa aparece como sugestão no campo.
  const textField=(label,key,placeholder,box=fields)=>{
    const row=document.createElement('label');row.style.cssText='display:grid;grid-template-columns:minmax(0,1fr) minmax(115px,1fr);align-items:center;gap:12px';
    const title=document.createElement('span');title.textContent=label;
    const input=document.createElement('input');input.type='text';input.maxLength=40;input.autocapitalize='characters';input.spellcheck=false;input.placeholder=placeholder;
    input.value=tools[selected][key]||'';
    input.style.cssText='width:100%;min-width:0;box-sizing:border-box;background:#161b22;color:white;border:1px solid #4a5665;border-radius:7px;min-height:44px;padding:8px;font-size:16px';
    input.onblur=()=>{input.value=input.value.trim().toUpperCase();};
    input.oninput=()=>{const v=input.value.trim().toUpperCase();if(v)tools[selected][key]=v;else delete tools[selected][key];syncLists();draw();};
    inputs[key]=input;row.append(title,input);box.append(row);
  };
  // WEB-FERR-ISO-02: forma, tamanho, raio e ângulo do suporte em listas; gravam o código curto ("D11", "93").
  // O código completo continua aceito em "Código completo (avançado)". Vazio = vale o cabeçalho do programa.
  let syncLists=()=>{};
  function selectRow(label,options,onchange){
    const row=document.createElement('label');row.style.cssText='display:grid;grid-template-columns:minmax(0,1fr) minmax(115px,1fr);align-items:center;gap:12px';
    const title=document.createElement('span');title.textContent=label;
    const input=document.createElement('select');input.style.cssText='width:100%;min-width:0;background:#161b22;color:white;border:1px solid #4a5665;border-radius:7px;min-height:44px;padding:8px;font-size:16px';
    input.onchange=()=>onchange(input.value);row.append(title,input);fields.append(row);
    const fill=(opts,value)=>{input.replaceChildren();for(const [v,l] of opts){const o=document.createElement('option');o.value=v;o.textContent=l;input.append(o);}input.value=value;};
    fill(options,'');return {input,fill};
  }
  function insertLists(p){
    const t=tools[selected];
    const progIso=p?parseInsertIso(p.iso):null, progHolder=p?parseHolderCode(p.holder):null;
    const shape=selectRow('Forma da pastilha',[],v=>{const t=tools[selected];if(!v){delete t.IsoCode;}else{const cur=parseInsertIso(t.IsoCode);const size=cur&&SIZES[v].includes(String(cur.edge).padStart(2,'0'))?String(cur.edge).padStart(2,'0'):SIZES[v][Math.floor((SIZES[v].length-1)/2)];t.IsoCode=v+size;}sync();draw();});
    const size=selectRow('Tamanho (aresta)',[],v=>{const t=tools[selected],cur=parseInsertIso(t.IsoCode);if(cur&&v){t.IsoCode=cur.shape+v;}sync();draw();});
    const radius=selectRow('Raio da ponta (mm)',[],v=>{tools[selected].CornerRadius=v===''?0:Number(v);sync();draw();updateLabels();});
    const holder=selectRow('Ângulo do suporte',[],v=>{const t=tools[selected];if(v)t.HolderCode=v;else delete t.HolderCode;sync();draw();});
    inputs.IsoCode=shape.input;inputs.CornerRadius=radius.input;inputs.HolderCode=holder.input;
    const adv=document.createElement('details');adv.style.cssText='color:#9baab9';
    const sum=document.createElement('summary');sum.textContent='Código completo (avançado)';sum.style.cssText='min-height:40px;line-height:40px;cursor:pointer';
    const advBox=document.createElement('div');advBox.style.cssText='display:flex;flex-direction:column;gap:8px';adv.append(sum,advBox);fields.append(adv);
    textField('Código ISO da pastilha','IsoCode',p?'do programa: '+p.iso:'ex.: DCMT11T308',advBox);
    textField('Código do suporte','HolderCode',p&&p.holder?'do programa: '+p.holder:'ex.: SDJCR2525M11',advBox);
    const isoText=inputs.IsoCode, holderText=inputs.HolderCode;inputs.IsoCode=shape.input;inputs.HolderCode=holder.input;
    const full=c=>c&&!/^[A-Z]\d{2}$/.test(c)&&!/^\d/.test(c);
    adv.open=full(t.IsoCode)||full(t.HolderCode);
    function sync(){
      const t=tools[selected],iso=parseInsertIso(t.IsoCode),hc=parseHolderCode(t.HolderCode);
      const shapeEmpty=progIso&&!t.IsoCode?'do programa: '+progIso.shape+' '+progIso.edge+' mm':'não informada';
      shape.fill([['',shapeEmpty],...SHAPES.map(c=>[c,c+' · '+ISO_NAMES[c]])],iso?iso.shape:'');
      const sz=iso?String(iso.edge).padStart(2,'0'):'';const sizes=iso?[...new Set([...SIZES[iso.shape],sz])].sort():[];
      size.fill(iso?sizes.map(v=>[v,(+v)+' mm'+(iso.short?'':' ('+iso.code.slice(0,4)+' '+v+')')]):[['',progIso&&!t.IsoCode?'do programa: '+progIso.edge+' mm':'escolha a forma']],sz);size.input.disabled=!iso;
      const r=+t.CornerRadius>0?+t.CornerRadius:'';const radii=r&&!RADII.includes(r)?[...RADII,r].sort((a,b)=>a-b):RADII;
      const nose=(iso&&iso.nose)||(progIso&&!t.IsoCode&&progIso.nose);
      radius.fill([['','vazio = 0,4 na simulação'+(nose?' (código: '+pt(nose)+')':'')],...radii.map(v=>[String(v),pt(v)])],r===''?'':String(r));
      const k=hc?hc.kappa:'';const kappas=k!==''&&!KAPPAS.some(q=>q[0]===k)?[...KAPPAS,[k,'']].sort((a,b)=>a[0]-b[0]):KAPPAS;
      const holderEmpty=progHolder&&!t.HolderCode&&!t.IsoCode?'do programa: '+pt(progHolder.kappa)+'° ('+progHolder.code+')':'não informado';
      holder.fill([['',holderEmpty],...kappas.map(([v,l])=>[String(v),pt(v)+'°'+(hc&&hc.code&&hc.kappa===v?' ('+hc.code+')':l?' (estilo '+l+')':'')])],k===''?'':String(k));
      if(document.activeElement!==isoText)isoText.value=t.IsoCode||'';
      if(document.activeElement!==holderText)holderText.value=t.HolderCode||'';
    }
    syncLists=sync;sync();
  }
  // CODE-ROSCA-01: pastilha (16ER; 11NR/16NR) e suporte/barra da lista; as medidas vêm da lista e podem ser mudadas (vazio = a da lista)
  function threadLists(p){
    const t=tools[selected],internal=t.Kind==='rosca-interna',ER=internal?'NR':'ER';
    const sizes=internal?['11','16']:['16','11'];
    const insert=selectRow('Pastilha',[],v=>{const t=tools[selected];if(v)t.IsoCode=v;else delete t.IsoCode;sync();draw();updateLabels();});
    const holder=selectRow(internal?'Barra':'Suporte',[],v=>{const t=tools[selected];if(v==='_outro'){t.HolderCode=t.HolderCode&&!findThreadHolder(t.HolderCode)?t.HolderCode:'OUTRO';}else if(v){t.HolderCode=v;const h=findThreadHolder(v);if(h&&!t.IsoCode)t.IsoCode=h.insert+ER;}else delete t.HolderCode;for(const k of THREAD_FIELDS)delete t[k];sync();draw();updateLabels();});
    inputs.IsoCode=insert.input;inputs.HolderCode=holder.input;
    const grid=document.createElement('div');grid.style.cssText='display:grid;grid-template-columns:repeat(auto-fill,minmax(88px,1fr));gap:8px';fields.append(grid);
    const boxes={};
    for(const [key,label] of internal?THREAD_INT_FIELDS:THREAD_EXT_FIELDS){
      const cell=document.createElement('label');cell.style.cssText='display:flex;flex-direction:column;gap:3px;font-size:12px;color:#9baab9';cell.textContent=label+' (mm)';
      const input=document.createElement('input');input.type='number';input.inputMode='decimal';input.step='any';input.min='0';
      input.style.cssText='width:100%;min-width:0;box-sizing:border-box;background:#161b22;color:white;border:1px solid #4a5665;border-radius:7px;min-height:44px;padding:8px;font-size:16px';
      input.oninput=()=>{const t=tools[selected],list=threadHolderOf({...t,[key]:undefined},internal)[key];const v=input.value===''?NaN:Number(input.value);if(!Number.isFinite(v)||v===list)delete t[key];else t[key]=v;draw();};
      input.onblur=()=>sync();
      boxes[key]=input;inputs[key]=input;cell.append(input);grid.append(cell);
    }
    const note=document.createElement('div');note.style.cssText='font-size:12px;color:#9baab9';fields.append(note);
    function sync(){
      const t=tools[selected],h=threadHolderOf(drawn(t),internal);
      const cur=(t.IsoCode||'').toUpperCase();
      const opts=[['','não informada'+(p&&p.iso&&!t.IsoCode?' (do programa: '+p.iso+')':' (desenho: '+h.insert+ER+')')],...sizes.map(z=>[z+ER,z+ER+' (aresta '+(z==='16'?'16,5':'11')+')'])];
      if(cur&&!opts.some(o=>o[0]===cur))opts.push([cur,cur]);
      insert.fill(opts,cur);
      const listed=THREAD_HOLDERS.filter(x=>x.internal===internal),code=(t.HolderCode||'').replace(/\s/g,'').toUpperCase(),known=findThreadHolder(code);
      holder.fill([['','não informado'+(p&&p.holder&&!t.HolderCode?' (do programa: '+p.holder+')':' (desenho padrão)')],...listed.map(x=>[x.code,x.code+(internal?' · Ø'+x.ThreadBarDiameter:' · '+x.ThreadShank+'×'+x.ThreadShank)]),['_outro','Outro: digitar as medidas'+(code&&!known&&code!=='OUTRO'?' ('+code+')':'')]],code?(known&&known.internal===internal?code:'_outro'):'');
      for(const [key,input] of Object.entries(boxes))if(document.activeElement!==input)input.value=String(h[key]).replace('.',',')===''?'':String(h[key]);
      note.textContent=h.standard&&!t.HolderCode?'Sem suporte: o desenho e o 3D usam o '+h.code+' como ilustração.':(Object.keys(boxes).some(k=>Number.isFinite(t[k]))?'Medidas mudadas por você valem sobre as da lista.':'Medidas da lista (valores típicos de catálogo): confira com o seu fornecedor.');
    }
    syncLists=sync;sync();
  }
  // O que o desenho usa: o código do cadastro; sem ele, o do cabeçalho do programa (a mesma regra do Core, SetupBinding.ProgramFirst)
  function drawn(t){
    if(THREAD.includes(t.Kind)){const q=programInserts[String(t.Number)];return q&&!t.HolderCode?{...t,HolderCode:q.holder,IsoCode:t.IsoCode||q.iso}:t;}
    const p=ISO_KINDS.includes(t.Kind)?programInserts[String(t.Number)]:null;
    if(!p||!p.iso||t.IsoCode)return t;
    return {...t,IsoCode:p.iso,HolderCode:t.HolderCode||p.holder};
  }
  function toolType(){
    const row=document.createElement('label');row.style.cssText='display:grid;grid-template-columns:minmax(0,1fr) minmax(115px,1fr);align-items:center;gap:12px';
    const label=document.createElement('span');label.textContent='Tipo de ferramenta';
    const input=document.createElement('select');input.style.cssText='width:100%;min-width:0;background:#161b22;color:white;border:1px solid #4a5665;border-radius:7px;min-height:44px;padding:8px;font-size:16px';
    const none=document.createElement('option');none.value='';none.textContent='Escolha o tipo';none.disabled=true;input.append(none);
    for(const [code,label] of KINDS){const option=document.createElement('option');option.value=code;option.textContent=label;input.append(option);}
    input.value=tools[selected].Kind;inputs.Kind=input;
    input.onchange=()=>{const t=tools[selected];t.Kind=input.value;if(LATHE.includes(t.Kind)){t.Diameter=NaN;}render();};
    row.append(label,input);fields.append(row);
  }
  function updateLabels(){
    count.textContent=tools.length?tools.length+' de 20 ferramentas cadastradas'+(tools.some(t=>t._fromProgram)?' · '+tools.filter(t=>t._fromProgram).length+' vindas do programa'+(pending().length?' ('+pending().map(t=>'T'+t.Number).join(', ')+' sem tipo: escolha o tipo, senão não são salvas)':''):''):'Nenhuma ferramenta cadastrada: valem a tabela e os comentários do programa.';
    add.disabled=tools.length>=20;remove.disabled=tools.length===0;selector.disabled=tools.length===0;
    [...selector.options].forEach((opt,i)=>opt.textContent=toolLabel(tools[i]));
  }
  // WEB-01 S3: a lista diz o que é a ferramenta; torno não tem Ø
  function toolLabel(t){
    const n=v=>Number.isFinite(+v)?(+v).toLocaleString('pt-BR',{maximumFractionDigits:3}):'?';
    const name=(KINDS.find(k=>k[0]===t.Kind)||[0,'escolha o tipo'])[1];
    const mark=t._fromProgram?' · do programa'+(t._comment?' ('+t._comment+')':''):'';
    if(THREAD.includes(t.Kind))return 'T'+t.Number+' · '+name+(t.IsoCode?' '+t.IsoCode:'')+(t.HolderCode&&t.HolderCode!=='OUTRO'?' · '+t.HolderCode:'')+mark;
    if(LATHE.includes(t.Kind))return 'T'+t.Number+' · '+name+(PARTING.includes(t.Kind)?' L'+n(t.InsertWidth)+(+t.CornerRadius>0?' R'+n(t.CornerRadius):''):(+t.CornerRadius>0?' R'+n(t.CornerRadius):''))+mark;
    return 'T'+t.Number+' · '+name+(Number.isFinite(+t.Diameter)?' Ø'+n(t.Diameter):'')+mark;
  }
  // Desenho ao vivo e conferência da geometria (as mesmas regras do Salvar), com o campo errado marcado
  function draw(){
    if(!tools.length){preview.innerHTML=toolSvg(null,'');preview.setAttribute('aria-label','Nenhuma ferramenta');return;}
    const t=tools[selected];
    let problem=checkTool(t);
    if(!problem&&tools.some((o,i)=>i!==selected&&o.Number===t.Number))problem={message:'O número T'+t.Number+' já está em outra ferramenta.',field:'Number'};
    const shown=drawn(t);
    if(!problem&&ISO_KINDS.includes(t.Kind)&&t.IsoCode&&!parseInsertIso(t.IsoCode))problem={message:'Código da pastilha não reconhecido: desenho padrão (80°).',field:'IsoCode',warn:true};
    preview.innerHTML=toolSvg(shown,toolLabel(t),problem);
    preview.setAttribute('aria-label',toolLabel(t)+(problem?': '+problem.message:': geometria OK'));
    for(const [k,el] of Object.entries(inputs)){const bad=problem&&problem.field===k;el.style.borderColor=bad?'#ff7b72':'#4a5665';el.style.boxShadow=bad?'0 0 0 1px #ff7b72':'none';el.setAttribute('aria-invalid',bad?'true':'false');}
  }
  function render(){
    selector.replaceChildren();
    tools.forEach((t,i)=>{const opt=document.createElement('option');opt.value=String(i);selector.append(opt);});
    selector.value=String(selected);fields.replaceChildren();for(const k of Object.keys(inputs))delete inputs[k];
    if(!tools.length){updateLabels();draw();return;}
    toolType();numeric('Número T','Number',true);
    // CODE-BEDAME-RAIO-01: bedame com raio nos cantos da frente (bedame esférico: R = metade da largura)
    if(PARTING.includes(tools[selected].Kind)){numeric('Largura do inserto (mm)','InsertWidth');numeric('Raio do canto (mm)','CornerRadius',false,true,'vazio = canto vivo');}
    if(ISO_KINDS.includes(tools[selected].Kind)){
      const p=programInserts[String(tools[selected].Number)];
      insertLists(p&&p.iso?p:null);}
    if(THREAD.includes(tools[selected].Kind))threadLists(programInserts[String(tools[selected].Number)]||null);
    if(!tools[selected].Kind){updateLabels();draw();return;}
    if(!LATHE.includes(tools[selected].Kind))numeric('Diâmetro de corte (mm)','Diameter');
    if(tools[selected].Kind==='fresa-toroidal')numeric('Raio de canto (mm)','CornerRadius');
    if(tools[selected].Kind==='broca')numeric('Ângulo da ponta (°)','TipAngle');
    if(!LATHE.includes(tools[selected].Kind)){numeric('Comprimento de corte (mm)','CuttingLength');numeric('Diâmetro do porta-ferramenta (mm)','HolderDiameter');
    numeric('Comprimento do porta-ferramenta (mm)','HolderLength');}
    updateLabels();draw();
  }
  render();
  return {
    validate(){
      if(tools.length>20)return 'Cadastre no máximo 20 ferramentas.';
      const nums=new Set();
      for(const t of tools){
        if(t._fromProgram&&!t.Kind)continue; // do programa sem tipo: não é salva
        if(!KINDS.some(k=>k[0]===t.Kind))return 'T'+t.Number+': escolha o tipo da ferramenta.';
        // campos que a tela não mostra para este tipo (o modelo do Core exige um valor; não são usados)
        const lathe=LATHE.includes(t.Kind),ok=v=>Number.isFinite(v)&&v>0;
        if(lathe){for(const [k,v] of [['Diameter',10],['CuttingLength',25],['HolderDiameter',35],['HolderLength',45]])if(!ok(t[k]))t[k]=v;}
        if(!PARTING.includes(t.Kind)&&!ok(t.InsertWidth))t.InsertWidth=3;
        if(t.Kind!=='broca'&&!ok(t.TipAngle))t.TipAngle=118;
        if(!lathe&&t.Kind!=='fresa-toroidal')t.CornerRadius=0;
        if(!lathe&&!['Diameter','CuttingLength','HolderDiameter','HolderLength'].every(k=>ok(t[k])))return 'T'+t.Number+': preencha Ø de corte, comprimento de corte e o porta-ferramenta.';
        if(PARTING.includes(t.Kind)&&!ok(t.InsertWidth))return 'T'+t.Number+': informe a largura do inserto.';
        if(PARTING.includes(t.Kind)&&!(Number.isFinite(t.CornerRadius)&&t.CornerRadius>=0&&t.CornerRadius<=t.InsertWidth/2+1e-9))return 'T'+t.Number+': o raio do canto vai de 0 até metade da largura do inserto.';
        if(t.Kind==='broca'&&!ok(t.TipAngle))return 'T'+t.Number+': informe o ângulo da ponta.';
        if(!Number.isInteger(t.Number)||t.Number<1||t.Number>9999||nums.has(t.Number))return 'Números T devem ser únicos, entre 1 e 9999.';
        nums.add(t.Number);
        if(!['Diameter','CuttingLength','HolderDiameter','HolderLength'].every(k=>Number.isFinite(t[k])&&t[k]>0&&t[k]<=100000))return 'Confira as dimensões das ferramentas.';
        if(!(Number.isFinite(t.InsertWidth)&&t.InsertWidth>0&&t.InsertWidth<=50))return 'T'+t.Number+': a largura do inserto vai de 0 até 50 mm.';
        if(!(Number.isFinite(t.CornerRadius)&&t.CornerRadius>=0&&(PARTING.includes(t.Kind)||t.CornerRadius<=t.Diameter/2)))return 'T'+t.Number+': o raio de canto vai de 0 até metade do diâmetro.';
        if(!(Number.isFinite(t.TipAngle)&&t.TipAngle>0&&t.TipAngle<180))return 'T'+t.Number+': o ângulo da ponta precisa estar entre 0° e 180°.';
        if(!ISO_KINDS.includes(t.Kind)&&!THREAD.includes(t.Kind)){delete t.IsoCode;delete t.HolderCode;}
        if(THREAD.includes(t.Kind)){if(t.HolderCode==='OUTRO')delete t.HolderCode;const bad=checkTool(t);if(bad)return 'T'+t.Number+': '+bad.message;}
        else for(const k of THREAD_FIELDS)delete t[k];
        if((t.IsoCode||'').length>40||(t.HolderCode||'').length>40)return 'T'+t.Number+': os códigos da pastilha e do suporte têm no máximo 40 caracteres.';
      }
      return null;
    },
    save(){
      // guarda o porta-ferramenta da última fresa/broca da lista como padrão das próximas
      const last=[...tools].reverse().find(t=>!LATHE.includes(t.Kind)&&t.Kind&&t.HolderDiameter>0&&t.HolderLength>0);
      if(last){try{localStorage.setItem('cc.holder',JSON.stringify({d:last.HolderDiameter,l:last.HolderLength}));}catch{}}
      data.Tools=tools.filter(t=>!(t._fromProgram&&!t.Kind)).map(t=>{const c={...t};delete c._fromProgram;delete c._comment;return c;});}
  };
}
