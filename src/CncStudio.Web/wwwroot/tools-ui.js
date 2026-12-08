// Cadastro local de até 20 ferramentas com desenho técnico dinâmico (WEB-FERR-DESENHO-01: desenho em tool-drawing.js).
import { toolSvg, checkTool, VIEWBOX, parseInsertIso } from './tool-drawing.js';
// Os códigos de tipo (fresa, fresa-esferica...) são os do modelo do Core (ToolKind); a lista pode ficar vazia.
const KINDS=[['fresa','Fresa de topo'],['fresa-esferica','Fresa esférica'],['fresa-toroidal','Fresa toroidal'],['broca','Broca'],['macho','Macho'],['fresa-facear','Fresa de facear'],
  ['torno-externa','Torno · Desbaste externo'],['torno-interna','Torno · Barra interna'],['bedame','Torno · Bedame externo'],['bedame-interno','Torno · Bedame interno'],['rosca-externa','Torno · Rosca externa'],['rosca-interna','Torno · Rosca interna']];
const LATHE=['torno-externa','torno-interna','bedame','bedame-interno','rosca-externa','rosca-interna'];
const PARTING=['bedame','bedame-interno'];
const ISO_KINDS=['torno-externa','torno-interna'];
export function mountToolEditor(parent, data, programInserts = {}) {
  // Valores só para completar o que veio do arquivo; ferramenta nova nasce vazia (WEB-01 S3: nada suposto)
  const defaults = () => ({Kind:'fresa',Number:1,Diameter:10,CornerRadius:0,TipAngle:118,CuttingLength:25,HolderDiameter:35,HolderLength:45,InsertWidth:3});
  const blank = n => ({Kind:'',Number:n,Diameter:NaN,CornerRadius:0,TipAngle:NaN,CuttingLength:NaN,HolderDiameter:NaN,HolderLength:NaN,InsertWidth:NaN});
  const tools = Array.isArray(data.Tools) ? data.Tools.map(t => ({...defaults(),...t})).slice(0,20) : [];
  let selected = 0;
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
  const numeric=(label,key,integer=false,optional=false)=>{
    const row=document.createElement('label');row.style.cssText='display:grid;grid-template-columns:minmax(0,1fr) minmax(115px,1fr);align-items:center;gap:12px';
    const title=document.createElement('span');title.textContent=label;
    const input=document.createElement('input');input.type='number';input.inputMode='decimal';input.step=integer?'1':'any';input.min=integer?'1':'0.001';input.required=!optional;input.value=Number.isFinite(tools[selected][key])&&!(optional&&tools[selected][key]===0)?String(tools[selected][key]):'';if(optional)input.placeholder='vazio = 0,4 na simulação';
    input.style.cssText='width:100%;min-width:0;box-sizing:border-box;background:#161b22;color:white;border:1px solid #4a5665;border-radius:7px;min-height:44px;padding:8px;font-size:17px';
    input.oninput=()=>{tools[selected][key]=input.value===''?(optional?0:NaN):Number(input.value);draw();updateLabels();};
    inputs[key]=input;row.append(title,input);fields.append(row);
  };
  // WEB-FERR-ISO-01: códigos opcionais (texto); vazio = ausente. O cabeçalho do programa aparece como sugestão no campo.
  const textField=(label,key,placeholder)=>{
    const row=document.createElement('label');row.style.cssText='display:grid;grid-template-columns:minmax(0,1fr) minmax(115px,1fr);align-items:center;gap:12px';
    const title=document.createElement('span');title.textContent=label;
    const input=document.createElement('input');input.type='text';input.maxLength=40;input.autocapitalize='characters';input.spellcheck=false;input.placeholder=placeholder;
    input.value=tools[selected][key]||'';
    input.style.cssText='width:100%;min-width:0;box-sizing:border-box;background:#161b22;color:white;border:1px solid #4a5665;border-radius:7px;min-height:44px;padding:8px;font-size:16px';
    input.onblur=()=>{input.value=input.value.trim().toUpperCase();};
    input.oninput=()=>{const v=input.value.trim().toUpperCase();if(v)tools[selected][key]=v;else delete tools[selected][key];draw();};
    inputs[key]=input;row.append(title,input);fields.append(row);
  };
  // O que o desenho usa: o código do cadastro; sem ele, o do cabeçalho do programa (a mesma regra do Core, SetupBinding.ProgramFirst)
  function drawn(t){
    const p=ISO_KINDS.includes(t.Kind)?programInserts[String(t.Number)]:null;
    if(!p||t.IsoCode)return t;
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
    count.textContent=tools.length?tools.length+' de 20 ferramentas cadastradas':'Nenhuma ferramenta cadastrada: valem a tabela e os comentários do programa.';
    add.disabled=tools.length>=20;remove.disabled=tools.length===0;selector.disabled=tools.length===0;
    [...selector.options].forEach((opt,i)=>opt.textContent=toolLabel(tools[i]));
  }
  // WEB-01 S3: a lista diz o que é a ferramenta; torno não tem Ø
  function toolLabel(t){
    const n=v=>Number.isFinite(+v)?(+v).toLocaleString('pt-BR',{maximumFractionDigits:3}):'?';
    const name=(KINDS.find(k=>k[0]===t.Kind)||[0,'escolha o tipo'])[1];
    if(LATHE.includes(t.Kind))return 'T'+t.Number+' · '+name+(PARTING.includes(t.Kind)?' L'+n(t.InsertWidth):(+t.CornerRadius>0?' R'+n(t.CornerRadius):''));
    return 'T'+t.Number+' · '+name+(Number.isFinite(+t.Diameter)?' Ø'+n(t.Diameter):'');
  }
  // Desenho ao vivo e conferência da geometria (as mesmas regras do Salvar), com o campo errado marcado
  function draw(){
    if(!tools.length){preview.innerHTML=toolSvg(null,'');preview.setAttribute('aria-label','Nenhuma ferramenta');return;}
    const t=tools[selected];
    let problem=checkTool(t);
    if(!problem&&tools.some((o,i)=>i!==selected&&o.Number===t.Number))problem={message:'O número T'+t.Number+' já está em outra ferramenta.',field:'Number'};
    const shown=drawn(t);
    if(!problem&&t.IsoCode&&!parseInsertIso(t.IsoCode))problem={message:'Código ISO não reconhecido: desenho padrão (80°).',field:'IsoCode',warn:true};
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
    if(PARTING.includes(tools[selected].Kind))numeric('Largura do inserto (mm)','InsertWidth');
    if(ISO_KINDS.includes(tools[selected].Kind)){numeric('Raio da ponta (mm)','CornerRadius',false,true);
      const p=programInserts[String(tools[selected].Number)];
      textField('Código ISO da pastilha (opcional)','IsoCode',p?'do programa: '+p.iso:'ex.: DCMT11T308');
      textField('Código do suporte (opcional)','HolderCode',p&&p.holder?'do programa: '+p.holder:'ex.: SDJCR2525M11');}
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
        if(!KINDS.some(k=>k[0]===t.Kind))return 'T'+t.Number+': escolha o tipo da ferramenta.';
        // campos que a tela não mostra para este tipo (o modelo do Core exige um valor; não são usados)
        const lathe=LATHE.includes(t.Kind),ok=v=>Number.isFinite(v)&&v>0;
        if(lathe){for(const [k,v] of [['Diameter',10],['CuttingLength',25],['HolderDiameter',35],['HolderLength',45]])if(!ok(t[k]))t[k]=v;}
        if(!PARTING.includes(t.Kind)&&!ok(t.InsertWidth))t.InsertWidth=3;
        if(t.Kind!=='broca'&&!ok(t.TipAngle))t.TipAngle=118;
        if(!lathe&&t.Kind!=='fresa-toroidal')t.CornerRadius=0;
        if(!lathe&&!['Diameter','CuttingLength','HolderDiameter','HolderLength'].every(k=>ok(t[k])))return 'T'+t.Number+': preencha Ø de corte, comprimento de corte e o porta-ferramenta.';
        if(PARTING.includes(t.Kind)&&!ok(t.InsertWidth))return 'T'+t.Number+': informe a largura do inserto.';
        if(t.Kind==='broca'&&!ok(t.TipAngle))return 'T'+t.Number+': informe o ângulo da ponta.';
        if(!Number.isInteger(t.Number)||t.Number<1||t.Number>9999||nums.has(t.Number))return 'Números T devem ser únicos, entre 1 e 9999.';
        nums.add(t.Number);
        if(!['Diameter','CuttingLength','HolderDiameter','HolderLength'].every(k=>Number.isFinite(t[k])&&t[k]>0&&t[k]<=100000))return 'Confira as dimensões das ferramentas.';
        if(!(Number.isFinite(t.InsertWidth)&&t.InsertWidth>0&&t.InsertWidth<=50))return 'T'+t.Number+': a largura do inserto vai de 0 até 50 mm.';
        if(!(Number.isFinite(t.CornerRadius)&&t.CornerRadius>=0&&t.CornerRadius<=t.Diameter/2))return 'T'+t.Number+': o raio de canto vai de 0 até metade do diâmetro.';
        if(!(Number.isFinite(t.TipAngle)&&t.TipAngle>0&&t.TipAngle<180))return 'T'+t.Number+': o ângulo da ponta precisa estar entre 0° e 180°.';
        if(!ISO_KINDS.includes(t.Kind)){delete t.IsoCode;delete t.HolderCode;}
        if((t.IsoCode||'').length>40||(t.HolderCode||'').length>40)return 'T'+t.Number+': os códigos da pastilha e do suporte têm no máximo 40 caracteres.';
      }
      return null;
    },
    save(){data.Tools=tools.map(t=>({...t}));}
  };
}
