// A fixed low-resolution viewport keeps the inspected mesh on the Orb's pixel grid.
(() => {
  const canvas = document.createElement("canvas");
  canvas.width = canvas.height = 80;
  canvas.className = "orbit-model";
  canvas.setAttribute("aria-hidden","true");
  const ctx = canvas.getContext("2d", {willReadFrequently:true});
  const bayer=[0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5];
  const reduced = matchMedia("(prefers-reduced-motion: reduce)");
  let current = -1, yaw = 0, pitch = .16, drag = null, last = 0, waitUntil = 0;
  function rotate(dx,dy) {
    yaw += dx;
    pitch = Math.max(-Math.PI/2, Math.min(Math.PI/2,pitch+dy));
    waitUntil = performance.now()+2200;
  }
  buttons.forEach((button,index) => {
    button.addEventListener("pointerdown", e => {
      if(e.button!==0 || drag) return;
      select(index);
      drag={id:e.pointerId,x:e.clientX,y:e.clientY};
      button.setPointerCapture(e.pointerId);
    });
    button.addEventListener("pointermove", e => {
      if(!drag || e.pointerId!==drag.id) return;
      rotate((e.clientX-drag.x)*.022,(e.clientY-drag.y)*.022);
      drag.x=e.clientX; drag.y=e.clientY;
    });
    button.addEventListener("lostpointercapture",()=>{drag=null;});
    button.addEventListener("keydown",e=>{
      const turn={KeyA:[-.22,0],KeyD:[.22,0],KeyW:[0,-.22],KeyS:[0,.22]}[e.code];
      if(turn){e.preventDefault();rotate(...turn);}
    });
  });
  function frame(now) {
    requestAnimationFrame(frame);
    if(document.hidden || dialog.open || now-last<50) return;
    if(current!==selected) {
      current=selected; yaw=-.28; pitch=.16;
      buttons[current].querySelector(".portrait").append(canvas);
    }
    if(!drag && !reduced.matches && now>waitUntil) yaw+=Math.min(now-last,100)*.0007;
    last=now;
    const cy=Math.cos(yaw), sy=Math.sin(yaw), cp=Math.cos(pitch), sp=Math.sin(pitch);
    const faces=[];
    for(const part of offerMeshes[current]){
      const points=[];
      for(let i=0;i<part.p.length;i+=3){
        const [x,y,z]=part.p.slice(i,i+3);
        const d=z*cy+x*sy;
        points.push([x*cy-z*sy,y*cp-d*sp,d*cp+y*sp]);
      }
      for(let i=0;i<part.t.length;i+=3){
        const a=points[part.t[i]], b=points[part.t[i+1]], c=points[part.t[i+2]];
        const ux=b[0]-a[0],uy=b[1]-a[1],uz=b[2]-a[2],vx=c[0]-a[0],vy=c[1]-a[1],vz=c[2]-a[2];
        const nx=uy*vz-uz*vy,ny=uz*vx-ux*vz,nz=ux*vy-uy*vx;
        const norm=Math.hypot(nx,ny,nz);
        if(!norm) continue;
        const light=.71+.49*Math.abs((-.46*nx+.75*ny-.48*nz)/norm);
        faces.push({a,b,c,z:a[2]+b[2]+c[2],color:part.c.map(v=>Math.round(v*light/6)*6)});
      }
    }
    faces.sort((a,b)=>b.z-a.z);
    ctx.clearRect(0,0,80,80);
    for(const f of faces){
      ctx.fillStyle='rgb('+f.color.join(',')+')';
      ctx.beginPath();ctx.moveTo(40+f.a[0]*.032,40-f.a[1]*.032);
      ctx.lineTo(40+f.b[0]*.032,40-f.b[1]*.032);ctx.lineTo(40+f.c[0]*.032,40-f.c[1]*.032);
      ctx.closePath();ctx.fill();ctx.strokeStyle=ctx.fillStyle;ctx.lineWidth=.45;ctx.stroke();
    }
    const pixels=ctx.getImageData(0,0,80,80);
    for(let pixel=0;pixel<6400;pixel++){
      const offset=pixel*4;
      if(!pixels.data[offset+3])continue;
      const threshold=bayer[((Math.floor(pixel/80)&3)*4)+(pixel%80&3)]/16;
      for(let channel=0;channel<3;channel++)
        pixels.data[offset+channel]=9*Math.floor(pixels.data[offset+channel]/9+threshold);
    }
    ctx.putImageData(pixels,0,0);
  }
  requestAnimationFrame(frame);
})();
