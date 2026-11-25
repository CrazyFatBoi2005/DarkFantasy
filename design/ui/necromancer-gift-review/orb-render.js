// Low-resolution portal glass. Coordinates and ordered dithering stay on the same pixel grid.
(() => {
  const canvas = document.querySelector(".orb-glass");
  const ctx = canvas.getContext("2d", { alpha: false });
  const reduced = matchMedia("(prefers-reduced-motion: reduce)");
  const bayer = [0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5];
  const colors = [[5,6,9],[12,12,22],[18,21,29],[37,31,53],[57,42,78],
    [77,54,111],[87,88,141],[88,130,170],[130,179,203],[200,220,225]];
  let frame, depth, field, shade, last = -100, previousFocus = -1;
  function hash(x,y) {
    const n = Math.sin(x*127.1+y*311.7)*43758.5453;
    return n-Math.floor(n);
  }
  function noise(x,y) {
    const i=Math.floor(x), j=Math.floor(y);
    let u=x-i, v=y-j;
    u=u*u*(3-2*u); v=v*v*(3-2*v);
    const a=hash(i,j), b=hash(i+1,j);
    return (a+(b-a)*u)*(1-v)+(hash(i,j+1)*(1-u)+hash(i+1,j+1)*u)*v;
  }
  function resize() {
    canvas.height=224;
    canvas.width=Math.max(1,Math.round(224*innerWidth/innerHeight));
    frame=ctx.createImageData(canvas.width,224);
    field=new Float32Array(canvas.width*224);
    depth=new Float32Array(field.length);
    shade=new Float32Array(field.length);
    for(let y=0;y<224;y++) for(let x=0;x<canvas.width;x++) {
      const i=y*canvas.width+x, u=(x-canvas.width*.5)/224, v=(y-110)/224;
      const r=Math.hypot(u/1.08,v/.57);
      const n=noise(u*4+30,v*4+11)*.56+noise(u*11,v*11)*.29+noise(u*32,v*32)*.15;
      field[i]=n*11+u*2-v*1.6;
      depth[i]=r;
      shade[i]=Math.min(1,Math.max(0,(r-.38)*1.45))*(.48+.52*n);
    }
    previousFocus=-1;
  }
  function paint(ms) {
    requestAnimationFrame(paint);
    if(document.hidden || ms-last<48) return;
    const focus=parseFloat(document.body.style.getPropertyValue("--focus")||"50")/100;
    if(reduced.matches && focus===previousFocus) return;
    previousFocus=focus; last=ms;
    const t=reduced.matches?0:ms*.00025, width=canvas.width;
    const pool=new Float32Array(width);
    for(let x=0;x<width;x++) pool[x]=Math.exp(-Math.pow((x/width-focus)*6,2));
    for(let y=0;y<224;y++) {
      const halo=Math.exp(-Math.pow((y/224-.48)*5,2));
      for(let x=0;x<width;x++) {
        const i=y*width+x, r=depth[i], phase=field[i];
        const wave=Math.sin(phase+t+.75*Math.sin(phase*1.62-t));
        const vein=Math.pow(Math.max(0,1-Math.abs(wave)*2.7),2);
        const rim=Math.max(0,1-Math.abs(r-.97-.022*wave)*38);
        const light=.62+shade[i]*(1.7+wave+vein*3.6)+rim*(2.4+1.6*wave)+halo*pool[x]*1.55;
        const level=Math.max(0,Math.min(colors.length-1,Math.floor(light+bayer[(y&3)*4+(x&3)]/16)));
        const color=colors[level], offset=4*i;
        frame.data[offset]=color[0]; frame.data[offset+1]=color[1]; frame.data[offset+2]=color[2]; frame.data[offset+3]=255;
      }
    }
    ctx.putImageData(frame,0,0);
  }
  resize(); addEventListener("resize",resize); requestAnimationFrame(paint);
})();
