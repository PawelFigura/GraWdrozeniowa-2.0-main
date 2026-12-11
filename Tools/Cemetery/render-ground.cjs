// Rebuild the 40 pixels/unit ground sprite: node Tools/Cemetery/render-ground.cjs
// Requires ffmpeg on PATH. The coordinates below are Unity map-local units, with north up.

const path = require('node:path');
const { execFileSync } = require('node:child_process');

const width = 8192, height = 4608, pixelsPerUnit = 40;
const gridScale = 8;
const cols = width / gridScale, rows = height / gridScale;
const routes = [
    { surface: 'dirt', halfWidth: 3.8, loop: true, points: [
        [-84,11], [-69,36], [-34,44], [1,37], [38,42], [72,32],
        [88,10], [80,-20], [56,-38], [21,-42], [-11,-38], [-48,-43], [-78,-29]
    ] },
    { surface: 'stone', halfWidth: 3.5, points: [
        [-103,-13], [-82,-8], [-64,1], [-37,-3], [-16,-4], [0,0],
        [22,6], [45,3], [68,-3], [88,1], [104,12]
    ] },
    { surface: 'stone', halfWidth: 2.8, points: [
        [-24,59], [-20,43], [-13,27], [-9,12], [0,0], [9,-12], [15,-27], [21,-42], [34,-59]
    ] },
    { surface: 'dirt', halfWidth: 2.8, points: [
        [-69,36], [-55,23], [-48,11], [-37,-3], [-41,-18], [-48,-43]
    ] },
    { surface: 'dirt', halfWidth: 3.0, points: [
        [38,42], [32,28], [29,16], [22,6], [38,-10], [48,-23], [56,-38]
    ] },
    { surface: 'dirt', halfWidth: 2.4, points: [
        [-41,-18], [-23,-25], [-3,-22], [15,-27], [31,-29], [48,-23]
    ] }
];

function smooth(value) {
    const t = Math.max(0, Math.min(1, value));
    return t * t * (3 - 2 * t);
}

function spline(a, b, c, d, t) {
    return 0.5 * (2*b + (-a+c)*t + (2*a-5*b+4*c-d)*t*t + (-a+3*b-3*c+d)*t*t*t);
}

function distanceFields() {
    const fields = {};
    for (const surface of ['stone', 'dirt']) fields[surface] = new Float32Array(rows*cols).fill(100);
    const unit = gridScale / pixelsPerUnit;
    function segment(field, a, b, radius) {
        const dx = b[0]-a[0], dy = b[1]-a[1];
        const left = Math.max(0, Math.floor((Math.min(a[0],b[0])-radius-3)/unit+cols/2));
        const right = Math.min(cols-1, Math.ceil((Math.max(a[0],b[0])+radius+3)/unit+cols/2));
        const top = Math.max(0, Math.floor(rows/2-(Math.max(a[1],b[1])+radius+3)/unit));
        const bottom = Math.min(rows-1, Math.ceil(rows/2-(Math.min(a[1],b[1])-radius-3)/unit));
        for (let y=top; y<=bottom; y++) for (let x=left; x<=right; x++) {
            const px=(x-cols/2)*unit-a[0], py=(rows/2-y)*unit-a[1];
            const t=Math.max(0, Math.min(1,(px*dx+py*dy)/(dx*dx+dy*dy)));
            const dist=Math.hypot(px-dx*t,py-dy*t)-radius;
            const index=y*cols+x;
            field[index]=Math.min(field[index],dist);
        }
    }
    for (const route of routes) {
        const points=route.points, count=points.length;
        const at=i=>points[route.loop ? (i+count)%count : Math.max(0, Math.min(count-1,i))];
        for(let i=0;i<(route.loop?count:count-1);i++) {
            let prev=at(i);
            for(let step=1;step<=12;step++) {
                const next=[0,1].map(k=>spline(at(i-1)[k],at(i)[k],at(i+1)[k],at(i+2)[k],step/12));
                segment(fields[route.surface],prev,next,route.halfWidth);
                prev=next;
            }
        }
    }
    return fields;
}

// Quilt small sample windows with different phases. Only a narrow strip at their edges blends.
// The resulting material wraps across its 1024-pixel boundary as well.
function quilt(sample, seed) {
    const size = 1024, step = 128, overlap = 9;
    const offsets = Array.from({length:64}, () => {
        seed = (Math.imul(seed,1664525)+1013904223) >>> 0;
        return [seed & 255,(seed >>> 14) & 255];
    });
    const output = Buffer.alloc(size*size*3);
    for(let y=0;y<size;y++) for(let x=0;x<size;x++) {
        const col=x>>7,row=y>>7;
        const blendX=smooth((x%step)/overlap),blendY=smooth((y%step)/overlap);
        function texel(dx,dy) {
            const [ox,oy]=offsets[((row+dy+8)%8)*8+(col+dx+8)%8];
            return (((y+oy)&255)*256+((x+ox)&255))*3;
        }
        const current=texel(0,0),west=texel(-1,0),north=texel(0,-1),nw=texel(-1,-1);
        for(let c=0;c<3;c++){
            const lower=sample[west+c]*(1-blendX)+sample[current+c]*blendX;
            const upper=sample[nw+c]*(1-blendX)+sample[north+c]*blendX;
            output[(y*size+x)*3+c]=Math.round(upper*(1-blendY)+lower*blendY);
        }
    }
    return output;
}
function terrain() {
    const side=256;
    const source=execFileSync('ffmpeg',['-v','error','-i',path.join(__dirname,'GroundMaterials.png'),
        '-vf','scale=512:512:flags=area','-pix_fmt','rgb24','-f','rawvideo','pipe:1']);
    const surfaces = Array.from({length:4},(_,tile)=>{
        const texture=Buffer.alloc(side*side*3);
        for(let y=0;y<side;y++) for(let x=0;x<side;x++) {
            const p=((y+(tile>>1)*side)*512+x+(tile%2)*side)*3;
            source.copy(texture,(y*side+x)*3,p,p+3);
        }
        return quilt(texture, 7727 + tile*101);
    });
    const output=Buffer.alloc(width*height*3);
    const fields=distanceFields();
    const weights=new Float32Array((cols+1)*(rows+1)*4);
    for(let gy=0;gy<=rows;gy++) for(let gx=0;gx<=cols;gx++) {
        const x=(gx-cols/2)/5,y=(rows/2-gy)/5;
        const j=Math.min(rows-1,gy)*cols+Math.min(cols-1,gx);
        const undulation=Math.sin(x*.48+y*.27)*.55+Math.sin(y*1.03-x*.67)*.34+Math.sin(x*2.7+y*1.8)*.16;
        // The circular court joins both paved axes. Smaller clearings mark route junctions.
        const court=Math.hypot(x,y)-8.5;
        const stone=Math.min(court,fields.stone[j]);
        const clearing=Math.min(Math.hypot((x+55)*.76,y-22)-7,Math.hypot(x-56,(y+23)*.82)-5);
        const dirt=Math.min(clearing,fields.dirt[j],stone-1.1);
        const shale=smooth((x-31+.32*y+9*Math.sin(y*.13)+7*Math.cos(x*.17))/18);
        const w=(gy*(cols+1)+gx)*4;
        weights[w]=shale;
        const patches=smooth((Math.sin(x*.13+y*.18)+.6*Math.cos(x*.31-y*.21)+.38*Math.sin(x*.7+y*.48)-.57)*.7);
        weights[w+1]=Math.max(patches*.48,smooth(.5-(dirt+undulation)*.65));
        weights[w+2]=smooth(.5-(stone+undulation*.65)*1.6);
        weights[w+3]=.94+.045*Math.sin(x*.16+y*.075)+.025*Math.cos(x*.35-y*.23);
    }
    for(let y=0;y<height;y++) {
        const gy=y>>3, fy=(y%8)/8;
        for(let x=0;x<width;x++) {
            const j=(gy*(cols+1)+(x>>3))*4, fx=(x%8)/8, below=j+(cols+1)*4;
            function weight(k) {
                const upper=weights[j+k]*(1-fx)+weights[j+4+k]*fx;
                const lower=weights[below+k]*(1-fx)+weights[below+4+k]*fx;
                return upper*(1-fy)+lower*fy;
            }
            const shale=weight(0),dirt=weight(1),pave=weight(2),light=weight(3);
            const texel=((y&1023)*1024+(x&1023))*3, dest=(y*width+x)*3;
            let inlay=0;
            if(Math.abs(x-width/2)<344 && Math.abs(y-height/2)<344) {
                const px=(x-width/2)/40,py=(y-height/2)/40;
                const radius=Math.hypot(px,py);
                if (Math.abs(radius-7.75)<.14 || Math.abs(radius-7.38)<.055) {
                    const joint=Math.abs(Math.sin(Math.atan2(py,px)*28));
                    inlay=joint<.08 ? -.12 : .20;
                }
                const large=Math.max(Math.abs(px),Math.abs(py)), small=Math.min(Math.abs(px),Math.abs(py));
                if(large+small*4.2<2.8) inlay=((px>py)!=(px>-py)) ? .26 : .13;
                if(Math.abs(radius-2.95)<.055) inlay=.17;
            }
            for(let c=0;c<3;c++) {
                const meadow=surfaces[0][texel+c]*(1-shale)+surfaces[3][texel+c]*shale;
                const earth=meadow*(1-dirt)+surfaces[1][texel+c]*dirt;
                const value=earth*(1-pave)+surfaces[2][texel+c]*pave;
                output[dest+c]=Math.min(255,Math.round((value*.80+6)*light+inlay*[107,99,77][c]));
            }
        }
    }
    const asset=path.resolve(__dirname,'../../Assets/Sprites/CemeteryArena.png');
    execFileSync('ffmpeg',['-v','error','-y','-f','rawvideo','-pixel_format','rgb24','-video_size',width+'x'+height,
        '-i','pipe:0','-frames:v','1','-compression_level','7',asset],{input:output});
}

if(require.main===module) terrain();
module.exports={routes,distanceFields};
