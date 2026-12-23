// V0.11: locally bundled editable templates, appearance and PDF copy.
const docTemplates={
 '会议纪要':'<h1>会议纪要</h1><p>会议日期：________　主持人：________</p><h2>议题</h2><p>填写会议议题与背景。</p><h2>决议与执行</h2><table><tr><th>事项</th><th>负责人</th><th>截止日期</th></tr><tr><td>待填写</td><td></td><td></td></tr></table><h2>下次会议</h2><p>待确定</p>',
 '项目周报':'<h1>项目周报</h1><p>项目：________　周期：________</p><h2>本周完成</h2><ul><li>填写完成事项</li></ul><h2>风险与问题</h2><p>填写风险、影响和处理计划。</p><h2>下周计划</h2><ol><li>填写计划</li></ol>',
 '工作计划':'<h1>工作计划</h1><p>负责人：________</p><h2>目标</h2><p>明确预期成果和验收条件。</p><table><tr><th>任务</th><th>优先级</th><th>预计完成</th><th>状态</th></tr><tr><td>待填写</td><td>普通</td><td></td><td>待处理</td></tr></table>',
 '简历':'<h1>姓名</h1><p>联系方式：________　求职方向：________</p><h2>个人简介</h2><p>填写简短介绍。</p><h2>工作经历</h2><p>公司 / 岗位 / 时间</p><h2>教育经历</h2><p>学校 / 专业 / 时间</p><h2>项目和技能</h2><ul><li>填写项目或技能</li></ul>',
 '采购需求':'<h1>采购需求单</h1><p>部门：________　申请日期：________</p><table><tr><th>编号</th><th>物品</th><th>规格</th><th>数量</th><th>用途</th></tr><tr><td>1</td><td></td><td></td><td></td><td></td></tr></table><h2>交付与验收</h2><p>填写预计交付时间及验收标准。</p>'
};
const sheetTemplates={
 '费用预算':[['项目','计划金额','实际金额','差额'],['材料','3000','0','=B2-C2'],['交通','1000','0','=B3-C3'],['其他','500','0','=B4-C4'],['合计','=SUM(B2:B4)','=SUM(C2:C4)','=B5-C5']],
 '库存台账':[['物品','期初','入库','出库','现存'],['示例物料','20','10','5','=B2+C2-D2'],['新物料','0','0','0','=B3+C3-D3']],
 '销售报价':[['项目','数量','单价','小计'],['项目一','1','0','=B2*C2'],['项目二','1','0','=B3*C3'],['合计','','','=SUM(D2:D3)']],
 '项目进度':[['任务','负责人','状态','完成率'],['需求确认','','待处理','0'],['开发','','待处理','0'],['验收','','待处理','0']],
 '考勤统计':[['姓名','应出勤','实出勤','缺勤'],['员工一','22','22','=B2-C2'],['员工二','22','21','=B3-C3'],['合计','=SUM(B2:B3)','=SUM(C2:C3)','=SUM(D2:D3)']]
};
function makeTemplate(type,name){
 if(type==='doc'&&docTemplates[name])return {type,data:{...newConfiguredDocument(),name,html:docTemplates[name]}};
 if(type==='sheet'&&sheetTemplates[name]){
  let s=newTab(name);sheetTemplates[name].forEach((row,r)=>row.forEach((v,c)=>{if(v!=='')s.cells[address(r,c)]=v;if(r===0)s.styles[address(r,c)]={bold:true,bg:'#ccece2',align:'center'}}));
  if(name==='项目进度'){s.validations=[{type:'list',items:['待处理','进行中','完成'],range:{r:1,c:2,r2:100,c2:2}}];for(let r=1;r<4;r++)s.styles[address(r,3)]={format:'percent'}}
  s.freeze={row:true,col:false};return {type,data:{name,active:0,sheets:[s]}}
 }throw Error('模板不存在')
}
function templateDialog(){
 let h='<p>模板内的示例数据仅供编辑参考，全部保存在本机。</p><h3>文档模板</h3><div class="template-tiles">'+Object.keys(docTemplates).map(n=>'<button class="btn outline" data-template-type="doc" data-template="'+n+'">'+n+'</button>').join('')+'</div><h3>表格模板</h3><div class="template-tiles">'+Object.keys(sheetTemplates).map(n=>'<button class="btn outline" data-template-type="sheet" data-template="'+n+'">'+n+'</button>').join('')+'</div>';
 modal('本地模板',h,[{label:'关闭',run:closeModal}]);
 for(let b of $('modalContent').querySelectorAll('[data-template]'))b.onclick=()=>{let t=makeTemplate(b.dataset.templateType,b.dataset.template);closeModal();addWorkspace(t.type,t.data)}
}
const THEME_KEY='chiikun-office-theme-v1';
function applyOfficeTheme(mode){document.documentElement.classList.toggle('office-dark',mode==='dark');try{localStorage.setItem(THEME_KEY,mode)}catch{}}
function themeDialog(){modal('外观','<p>仅改变应用工具栏、侧栏和背景，文档纸张及打印颜色保持不变。</p>',[{label:'浅色',run:()=>{applyOfficeTheme('light');closeModal()}},{label:'深色',primary:true,run:()=>{applyOfficeTheme('dark');closeModal()}},{label:'取消',run:closeModal}])}
function installV11(){
 let template=document.createElement('button');template.className='nav';template.textContent='本地模板';template.onclick=templateDialog;$('settingsOpen').before(template);
 let theme=document.createElement('button');theme.className='nav';theme.textContent='外观';theme.onclick=themeDialog;$('settingsOpen').before(theme);
 try{applyOfficeTheme(localStorage.getItem(THEME_KEY)==='dark'?'dark':'light')}catch{}
}
