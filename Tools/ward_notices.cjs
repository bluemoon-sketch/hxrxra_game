// From the project root with @napi-rs/canvas and the Windows Korean fonts installed:
// node Tools/ward_notices.cjs path/to/KyoboHandwriting2025lyb.ttf
const {createCanvas, loadImage, GlobalFonts} = require('@napi-rs/canvas');
const fs = require('node:fs');
const assets = 'Assets/Game/Resources';
GlobalFonts.registerFromPath(assets+'/Pretendard-Medium.otf', 'Body');
const ink='#242d2a', green='#114746', ivory='#f6ecd7', red='#924432';
const W=1080, H=1528;
const canvas=createCanvas(W,H), ctx=canvas.getContext('2d');
function box(x,y,w,h,c=green) {
    ctx.fillStyle=c;
    ctx.fillRect(x,y,w,h);
}
function text(value,x,y,size,color=ink,font='Body',align='left',weight=0) {
    ctx.fillStyle=ctx.strokeStyle=color;
    ctx.textAlign=align;
    ctx.font=size+'px "'+font+'"';
    ctx.lineJoin='round';
    if(weight){ ctx.lineWidth=weight; ctx.strokeText(value,x,y); }
    ctx.fillText(value,x,y);
}
function page(number,label) {
    box(0,0,W,H,ivory);
    box(0,0,W,148);
    box(0,156,W,4);
    box(66,62,68,24,ivory);
    box(88,40,24,68,ivory);
    text('명숙종합병원',161,94,53,ivory,'Batang','left',2);
    text(label,1012,92,40,ivory,'Body','right');
    box(66,1396,948,4);
    box(66,1406,948,1);
    text(number===1?'환자 중심의 의료서비스로 여러분의 건강을 지키겠습니다.':'환자 여러분의 건강과 행복을 위해 최선을 다하겠습니다.',66,1470,34,green);
    text('0'+number+' / 02',1014,1470,31,green,'Body','right');
}
// Slightly worn ink, two paper creases, and darkened exposed edges.
function print(name,seed) {
    const noise=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296);
    const data=ctx.getImageData(0,0,W,H), p=data.data;
    for(let y=0;y<H;y++)for(let x=0;x<W;x++) {
        const i=(y*W+x)*4;
        const edge=Math.min(x,W-1-x,y,H-1-y);
        const stain=Math.exp(-edge/22)*(28+17*Math.sin(x*.033+y*.017)+noise()*18);
        const fold=Math.abs(y-.5*H+Math.sin(x*.01)*1.2);
        const grain=(noise()+noise()-1)*21+(fold<1.4?13:fold<5?-7:0);
        for(let c=0;c<3;c++)p[i+c]+=grain-stain*(.6+.23*c);
    }
    ctx.putImageData(data,0,0);
    fs.writeFileSync(assets+'/WardClutter/'+name+'.png',canvas.toBuffer('image/png'));
}
async function main() {
    const face=await loadImage('Tools/NoticeArt/Kang.png');
    page(1,'의료진 부임 안내');
    box(66,222,438,546);
    ctx.drawImage(face,69,225,432,540);
    text('외과 전문의',556,283,49,green);
    text('강현석',550,406,105,ink,'Batang','left',4);
    text('과장',908,403,53,ink,'Batang','left',2);
    box(556,450,458,3);
    text('진료 개시일',556,523,38,green);
    text('10월 4일',556,602,69,red,'Body','left',2);
    text('진료 장소',556,686,38,green);
    text('본관 2층 외과 제1진료실',556,753,42,ink,'Body','left',1);
    box(66,831,948,2);
    ['환자 한 분 한 분의 소중한 생명을 지키기 위해',
     '풍부한 임상 경험과 숙련된 수술 역량을 갖춘',
     '강현석 과장이 새롭게 부임하였습니다.'].forEach((s,i)=>text(s,540,935+i*79,46,ink,'Body','center'));
    box(66,1177,948,142,green);
    text('“생명을 살리는 일에 타협하지 않겠습니다.”',540,1266,46,ivory,'Batang','center',1);
    print('KangNotice',120);
    page(2,'외과 전문의  |  강현석 과장');
    function list(title,y,items) {
        box(66,y,13,60,red);
        text(title,110,y+50,56,green,'Batang','left',2);
        box(66,y+87,948,2);
        items.forEach((s,i)=>{
            const baseline=y+161+i*76;
            box(90,baseline-23,12,12,green);
            if(/^[前現]/.test(s)) {
                text(s[0],135,baseline,44,green,"Batang");
                text(s.slice(2),193,baseline,46);
            } else text(s,135,baseline,46);
        });
    }
    list('주요 약력',228,[
        '성림대학교 의과대학 졸업',
        '성림대학교 대학원 의학박사',
        '前 성림대학교병원 외과 전임의',
        '前 신록의료재단 외과 수술센터장',
        '前 대한임상의학연구원 책임연구원',
        '現 명숙종합병원 외과 과장'
    ]);
    list('전문 진료 및 수술 분야',867,[
        '간·담도·췌장 질환 수술',
        '위장관 및 복부 종양 수술',
        '중증 외상 및 응급 수술',
        '장기이식 및 혈관 재건 수술',
        '복강경 및 최소침습 수술'
    ]);
    print('KangProfile',121);
    box(0,0,W,H,ivory);
    box(0,0,W,390,'#16415b');
    text('임상시험 참여자 모집',70,103,54,ivory,'Body','left',1);
    box(70,150,936,2,'#a4c9c4');
    text('건강한 미래를 함께 만들어갈',70,249,68,'#d6eddf','Body','left',2);
    text('임상연구 참여자를 모집합니다',70,341,71,ivory,'Body','left',2);
    text('본원 임상의학연구센터에서는 신경계 질환 치료제 개발을',70,475,42);
    text('위한 임상연구 참여자를 모집하고 있습니다.',70,537,42);
    function group(title,y,lines) {
        text(title,70,y,54,'#16415b','Body','left',2);
        box(330,y-20,679,2,'#428593');
        lines.forEach((line,i)=>{
            box(77,y+59+i*67,13,13,'#42798a');
            text(line,117,y+82+i*67,46);
        });
    }
    group('모집 대상',645,['만 19세 이상 55세 이하 성인 남녀','장기 입원 및 경과 관찰이 가능하신 분','연구 기간 중 외부 일정이 없으신 분']);
    group('참여 혜택',975,['종합건강검진 무료 제공','입원 기간 중 숙식 제공','연구 참여 사례비 최대']);
    text('480만 원',556,1191,56,red,'Body','left',2);
    text('지급',796,1191,46);
    text('모집 인원 충원 시 조기 마감됩니다.',70,1318,40);
    box(0,1385,W,143,'#16415b');
    text('명숙종합병원 임상의학연구센터',66,1474,43,ivory);
    text('내선 3504',1014,1474,48,ivory,'Body','right',1);
    print('TrialRecruitment',122);

    box(0,0,W,H,'#f7eedb');
    ctx.strokeStyle=red;ctx.lineWidth=5;ctx.strokeRect(39,39,W-78,H-78);
    ctx.lineWidth=2;ctx.strokeRect(50,50,W-100,H-100);
    text('보호자 면회 제한 안내',540,173,54,red,'Batang','center',2);
    box(98,230,884,4,red);
    text('일부 병동 면회 일시 중단 안내',540,350,65,ink,'Batang','center',2.3);
    function lines(y,rows){
        rows.forEach((line,i)=>text(line,98,y+70*i,45));
    }
    lines(486,['원내 감염 예방 및 입원환자의 안정을 위하여','아래 병동의 면회를 일시적으로 제한합니다.']);
    box(95,660,890,207,'#eaddca');
    box(95,660,890,3,red);
    box(95,762,890,2,'#b59a83');
    box(95,864,890,3,red);
    text('대상 병동',122,727,42,red,'Body','left',1);
    text('시행 일자',122,831,42,red,'Body','left',1);
    text('제5병동 및 특별관찰실',345,727,43);
    text('10월 16일부터 별도 공지 시까지',345,831,43);
    lines(981,['환자의 건강 상태 및 치료 경과에 관한 문의는','담당 의료진을 통해서만 가능합니다.']);
    lines(1168,['전화 연결 및 개인 물품 전달 역시 제한되오니','양해 부탁드립니다.']);
    text('병 원 장',540,1407,64,ink,'Batang','center',2);
    print('VisitingNotice',123);

    const kim=await loadImage('Tools/NoticeArt/Kim.png');
    box(0,0,W,H,'#f5f1e8');
    box(54,54,972,161,'#232222');
    text('제 동생을 찾습니다.',540,171,98,'#faf6ee','Body','center',5);
    ctx.drawImage(kim,56,268,404,505);
    text('김수현',508,373,91,ink,'Body','left',4);
    text('(여, 24세)',772,371,51);
    box(508,421,512,3,ink);
    ['10월 8일 오전 11시경','본원에서 검사를 받기 위해','방문한 이후 연락이','두절되었습니다.'].forEach((s,i)=>text(s,508,513+72*i,47));
    text('마지막으로 확인된 장소는 2층 채혈실 앞입니다.',56,878,48,ink,'Body','left',1.1);
    text('회색 후드티와 검은색 바지를 입고 있었으며',56,970,47);
    text('왼쪽 손목에 작은 화상 자국이 있습니다.',56,1038,47);
    box(56,1108,968,2,ink);
    text('사소한 정보라도 좋습니다.',540,1201,51,ink,'Body','center',1.2);
    text('목격하신 분은 꼭 연락 부탁드립니다.',540,1276,51,ink,'Body','center',1.2);
    // Pass a local copy of Kyobo Handwriting 2025 as the first argument.
    if(!GlobalFonts.registerFromPath(process.argv[2],'Ballpoint'))throw Error('Missing handwriting font');
    ctx.save();
    ctx.translate(54,1446);ctx.rotate(-.041);ctx.transform(1,0,-.13,1,0,0);
    text('원내 무단 게시물 부착 금지. 즉시 철거 바랍니다.',0,0,60,'#ac1e28','Ballpoint');
    ctx.beginPath();ctx.moveTo(546,24);ctx.quadraticCurveTo(611,16,764,18);
    ctx.strokeStyle='#af1f2a';ctx.lineWidth=3;ctx.stroke();
    ctx.restore();
    print('MissingSuhyeon',124);
}
main();