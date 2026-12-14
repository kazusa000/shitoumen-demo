"""Dusk exposure sheets. All frame numbers are on the edited 30 fps dialogue clock.
Body: frame chest-yaw bow lean weight shoulder. Head and pupils are absolute
and local angles respectively. Hand: frame pose [out forward up [grip]],
relative to the character's shoulder span centre. All displacements in mm.
A missing first key means the actual final pose of the preceding line.
"""
# Pelvis x y z yaw pitch roll, including loaded knee and sofa poses.
weight = dict(
 C=(0,0,-18,0,0,0), R=(-23,4,-18,-6,0,-2), L=(23,4,-18,6,0,2),
 r=(-12,2,-16,-3,0,-1), l=(12,2,-16,3,0,1),
 RR=(-37,-6,-22,-9,2,-3), LL=(37,-6,-22,9,2,3),
 br=(-22,15,-18,-6,-3,-2), bl=(22,15,-18,6,-3,2),
 up=(2,7,-13,1,-2,0), bk=(4,23,-23,0,-5,0),
 down=(-3,-6,-31,0,4,0), f=(2,-19,-25,0,5,0),
 fr=(-21,-18,-27,-7,5,-2), fl=(21,-18,-27,7,5,2),
 reach=(-31,-22,-32,-11,6,-3), offer=(30,-23,-32,11,6,3),
 seatM=(-8,115,-354,-3,8,0), pickM=(-11,89,-355,8,53,-2),
 pullM=(-12,91,-352,8,49,-1), seatK=(-6,116,-386,-3,4,0),
 leanK=(-15,105,-387,1,36,-1), sitK=(13,119,-385,4,2,1),
 backK=(-9,127,-382,-3,-2,-1))
# right protraction/elevation, left protraction/elevation
shoulder = dict(n=(2,-2,1,-3),u=(-4,3,-4,4),b=(-6,-3,-7,-4),h=(10,6,9,7),
 c=(9,1,10,2),s=(4,0,5,-1),r=(10,2,0,-2),R=(17,6,-4,-1),
 l=(0,-2,10,2),L=(-5,0,17,6),x=(12,7,12,8),p=(17,3,16,2),
 e=(-6,6,-4,7),a=(6,7,0,-3),d=(0,-4,6,7),q=(14,-2,6,-4),
 t=(6,-2,14,-3),k=(0,1,6,1),v=(7,1,0,0),w=(14,4,13,3))
grips=dict(
 soft=(.22,.31,.39,.45,.32,.49),loose=(.32,.46,.54,.62,.44,.37),
 curl=(.52,.68,.76,.83,.57,.23),fist=(.88,.94,.96,.93,.8,.09),
 pinch=(.36,.63,.77,.84,.68,.18),fan=(.015,.055,.11,.21,.08,1.22),
 open=(.075,.14,.21,.29,.14,.83),flat=(.05,.08,.09,.13,.23,.27),
 point=(.01,.81,.9,.93,.64,.19),search=(.035,.41,.62,.74,.34,.48),
 taste=(.01,.65,.79,.87,.47,.21),phone=(.39,.51,.63,.69,.34,.28),
 tap=(.44,.52,.65,.7,.76,.22),grasp=(.57,.58,.67,.68,.66,.42),
 stop=(.02,.04,.11,.15,.07,1.38),four=(.04,.07,.07,.1,.79,.86),
 shy=(.39,.56,.67,.78,.46,.32),lift=(.18,.27,.25,.32,.2,.77))
# Right hand in a 470 mm arm rig, mirrored for left. Finger, dorsal and
# elbow vectors are authored separately to distinguish palm and edge.
poses=dict(
 pick=(90,-287,208,-.25,-1,.81,-.76,.86,.54,-1,.2,-1,.55,'grasp'),
 hang=(247,-53,-437,-.06,-.25,-1,-1,-.28,0,-.55,1,0,.45,'soft'),
 back=(274,22,-426,-.19,-.06,-1,-1,-.18,.04,-.63,1,0,.44,'loose'),
 low=(253,-146,-347,.03,-.74,-1,-1,-.24,-.12,-1,.87,-.25,.51,'loose'),
 waist=(211,-118,-330,.48,-.41,-1,-1,-.64,0,-1,.55,-.34,.5,'soft'),
 hip=(198,-89,-286,.65,.1,-.84,-1,-.75,-.16,-1,.72,-.37,.46,'loose'),
 lap=(139,-259,-315,.31,-.85,-.54,-1,-.1,.64,-1,.27,-.67,.51,'soft'),
 fold=(55,-213,-182,.93,-.14,.28,-.35,-1,.04,-1,.15,-1,.55,'loose'),
 tuck=(137,-205,-113,.62,-.09,.79,-.79,-.68,0,-1,.1,-1,.54,'curl'),
 heart=(81,-178,-99,.86,.12,.54,-.22,-1,.16,-1,.19,-1,.55,'soft'),
 hold=(120,-205,-65,.4,.04,.84,-1,-.49,0,-1,.11,-1,.55,'shy'),
 chin=(109,-188,24,.56,.14,.94,-.76,-.77,.04,-1,.1,-1,.54,'search'),
 lip=(101,-186,92,.53,.26,.88,-.77,-.73,.02,-1,.07,-1,.54,'taste'),
 ear=(183,-129,95,.18,.22,1,-1,-.32,.07,-1,.14,-1,.52,'shy'),
 guard=(235,-254,18,-.21,-.27,1,-.96,.28,.04,-1,.09,-1,.53,'open'),
 wave=(256,-186,64,-.42,-.01,1,-.27,1,.05,-1,.1,-1,.54,'fan'),
 greet=(208,-209,78,.32,-.07,1,-.23,1,.11,-1,.08,-1,.54,'open'),
 stop=(220,-342,21,-.15,-.54,.9,-.15,1,.34,-1,.07,-1,.53,'stop'),
 count=(197,-251,35,.025,-.15,1,-.92,-.42,.09,-1,.08,-1,.55,'point'),
 high=(302,-216,129,-.42,-.21,1,-1,-.35,-.3,-1,.09,-1,.54,'fist'),
 call=(158,-286,-42,.25,-.36,1,-1,-.48,.03,-1,.15,-1,.57,'phone'),
 read=(112,-333,-91,.49,-.41,.84,-.74,-.87,-.17,-1,.11,-1,.58,'phone'),
 bridge=(189,-304,-131,.09,-1,.16,-.95,-.31,-.43,-1,.14,-1,.56,'soft'),
 aim=(218,-427,-52,-.12,-1,.19,-1,-.08,.04,-1,.03,-1,.55,'point'),
 trace=(144,-352,-131,.33,-1,-.13,-1,-.32,.29,-1,.08,-1,.57,'search'),
 show=(284,-302,-95,-.65,-1,.16,-.43,-.23,-1,-1,.14,-1,.59,'lift'),
 palm=(191,-300,-64,.04,-1,.48,-.54,-.27,-1,-1,.11,-1,.59,'open'),
 out=(384,-305,6,-.87,-.72,.23,-.33,-.18,-1,-1,.11,-1,.62,'fan'),
 fling=(398,-285,75,-.92,-.71,.56,-.39,-.17,-1,-1,.13,-1,.62,'fan'),
 down=(218,-380,-182,-.14,-1,-.5,-1,-.12,.33,-1,.14,-1,.54,'point'),
 scoop=(130,-333,-192,.31,-1,-.56,-.88,-.17,.54,-1,.17,-1,.51,'pinch'),
 sample=(96,-346,-130,.29,-1,-.64,-.96,-.31,.24,-1,.12,-1,.48,'taste'),
 tray=(182,-372,-148,.27,-1,-.19,-.86,-.1,.67,-1,.04,-1,.47,'grasp'))
# Distinct eyebrow / lid / mouth accents. Strength in percent per pose.
expressions=[
 dict(wry='SmirkEyes75 BrowLeft58 Crooked77 CornersUp19',laugh='LaughEyes96 BrowRaise42 CornersUp96',
 king='SmirkEyes59 BrowRight52 CornersUp69 Crooked31',ready='ResolveEyes74 BrowKnit48 CornersUp26',
 dry='ExhaustedEyes67 BrowLeft67 CornersDown24',watch='SeriousEyes65 BrowKnit33 CornersDown23',
 win='JoyEyes72 BrowRaise38 CornersUp81',shock='WideEyes94 DisbeliefEyes39 BrowRaise94 CornersDown60',
 no='RageEyes77 BrowKnit82 CornersDown79',what='DisbeliefEyes80 BrowLeft80 BrowRaise34 CornersDown38',
 care='WorryEyes68 BrowKnit29 CornersDown39',fear='FearEyes77 BrowRaise74 CornersDown61',
 ask='BrowLeft87 SmirkEyes32 Crooked48',soft='JoyEyes31 CornersUp42 BrowRight21',
 steel='ResolveEyes94 BrowKnit69 CornersDown21',read='SeriousEyes42 BrowLeft42 CornersDown23'),
 dict(test='KFocus73 KFocusBrow72 KPress56',cold='KDefiant58 KDefiantBrow71 KPress69',
 mad='KFury93 KFuryBrow96 KClench78',shock='KAstonished96 KAstonishedBrow98 KGasp78',
 doubt='KFocus47 KDefiantBrow62 KFrown53',scare='KTerror81 KTerrorBrow64 KGasp45',
 hurt='KHurt62 KHurtBrow71 KTremble42',bash='KBashful78 KBashfulBrow71 KHalfSmile36',
 shy='KBashful84 KBashfulBrow64 KPress73',spark='KAstonished66 KAstonishedBrow49 KHalfSmile46',
 bite='KFocus49 KFocusBrow38 KGasp49',taste='KFocus35 KFocusBrow54 KPress84',
 smile='KSmile57 KSmileBrow37 KSmileLip49',snap='KDefiant71 KFuryBrow76 KFrown73',
 blank='KAstonished43 KAstonishedBrow54 KPress21',melt='KBashful59 KSmileBrow53 KHalfSmile71'),
 dict(joy='BrowJoy83 LidJoy94 LipJoy95',beam='BrowJoy73 LidSmile67 LipJoy86',
 warm='BrowSmile57 LidSmile50 LipSmile73',ask='BrowConfused72 LidConfused58 LipPurse43',
 wow='BrowStartle94 LidStartle98 LipStartle89',oh='BrowStartle65 LidStartle58 LipStartle44',
 afraid='BrowFear94 LidFear87 LipFear77',worry='BrowWorry78 LidWorry62 LipWorry58',
 tryit='BrowScowl59 LidScowl35 LipPurse62',fun='BrowJoy74 LidSmile37 LipGrin91',
 think='BrowPurse60 LidConfused32 LipPurse51',sad='BrowHurt63 LidHurt44 LipHurt45',
 proud='BrowJoy78 LidJoy75 LipSmile76',lit='BrowJoy72 LidStartle44 LipJoy71')]

import re
def rows(s):
    for k in s.split():
        f,*v=k.split(':')
        yield int(f),v

def compile_take(role,n,entry,prev,last):
    body,head,eyes,right,left,mood,blink=entry
    tracks={name:[] for name in ('pelvis','body','head','eyes','right','left','rg','lg','mood')}
    for f,(yaw,bow,lean,w,s) in rows(body):
        tracks['pelvis'].append((f,*weight[w]))
        tracks['body'].append((f,int(yaw),int(bow),int(lean),*shoulder[s]))
    for field,src in (('head',head),('eyes',eyes)):
        for f,v in rows(src):
            tracks[field].append((f,*map(float,v)))
    for field,src,sg in [('right',right,1),('left',left,-1)]:
        for f,(label,*v) in rows(src):
            x,y,z,dx,dy,dz,nx,ny,nz,px,py,pz,t,g=poses[label]
            if len(v)%3:g=v.pop()
            a,b,c=map(int,v or (0,0,0))
            scale=[1.04,1,.824][role]
            tracks[field].append((f,-sg*(x+a)*scale,(y-b)*scale,(z+c)*scale,dx*sg,dy,dz,nx*sg,ny,nz,px*sg,py,pz,t))
            tracks[field[0]+'g'].append((f,*grips[g]))
    for f,(m,*v) in rows(mood):
        factor=float(v[0]) if v else 100
        values={}
        for key in expressions[role][m].split():
            channel,amount=re.fullmatch(r'([A-Za-z]+)(\d+)',key).groups()
            values[channel]=min(1,int(amount)*factor/10000)
        tracks['mood'].append((f,values))
    for name,keys in tracks.items():
        if not keys or keys[0][0]!=1:keys.insert(0,(1,*prev[name][-1][1:]))
        assert all(1<=a[0]<b[0]<=last for a,b in zip(keys,keys[1:])),(role,n,name,keys)
    face={k:[(f,d.get(k,0)) for f,d in tracks['mood']] for k in sorted(set().union(*(d.keys() for f,d in tracks['mood'])))}
    face['Blink']=[(1,0)]
    for f,v in rows(blink):
        hold,level=map(int,v or (1,100))
        curve=face['Blink']
        assert curve[-1][0]<f-3 and f+hold+4<=last
        curve.extend([(f-3,0),(f,level/100)])
        if hold:curve.append((f+hold,level/100))
        curve.append((f+hold+4,0))
    return tracks,face
