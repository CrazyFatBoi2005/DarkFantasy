import { readFileSync, writeFileSync } from "node:fs";
import { deflateSync } from "node:zlib";

const root = new URL("../../../", import.meta.url);
const source = new URL("Assets/Game/Art/Watcher/Map/FranksConveyorMap.asset", root);
const maps = [...readFileSync(source, "utf8").matchAll(/^  _typelessdata: ([a-f0-9]+)$/gm)];
const side = 384;

function crc32(bytes) {
  let crc = -1;
  for (const byte of bytes) {
    crc ^= byte;
    for (let bit = 0; bit < 8; bit++) crc = (crc >>> 1) ^ ((crc & 1) ? 0xedb88320 : 0);
  }
  return (crc ^ -1) >>> 0;
}
function chunk(name, payload) {
  const result = Buffer.alloc(payload.length + 12);
  result.writeUInt32BE(payload.length);
  result.write(name, 4);
  payload.copy(result, 8);
  result.writeUInt32BE(crc32(result.subarray(4, payload.length + 8)), payload.length + 8);
  return result;
}
for (const [index, floor] of ["farm", "intake"].entries()) {
  const pixels = Buffer.from(maps[index][1], "hex");
  const stride = side * 3;
  if (pixels.length !== stride * side) throw new Error("Expected RGB24 data");
  const lines = Buffer.alloc(side * (stride + 1));
  for (let y = 0; y < side; y++)
    pixels.copy(lines, y * (stride + 1) + 1, (side - y - 1) * stride, (side - y) * stride);
  const header = Buffer.alloc(13);
  header.writeUInt32BE(side);
  header.writeUInt32BE(side, 4);
  header[8] = 8; header[9] = 2;
  const png = Buffer.concat([Buffer.from("89504e470d0a1a0a","hex"), chunk("IHDR",header),
    chunk("IDAT",deflateSync(lines)), chunk("IEND",Buffer.alloc(0))]);
  writeFileSync(new URL("docs/validation/map-ui/catalog-" + floor + ".png", root), png);
}
