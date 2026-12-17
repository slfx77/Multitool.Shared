// SPDX-License-Identifier: 0BSD
import {createHash} from "node:crypto";
import assert from "node:assert/strict";

// Preserve offsets for navigation and search. Never copy audio data into the hosted sample.
export function prepareMixed(catalog, bytes) {
  const file=catalog.find(f=>f.id==="mixed");
  const digest=data=>createHash("sha256").update(data).digest("hex");
  assert.equal(digest(bytes),file.sha256);
  const preview=Buffer.alloc(bytes.length);
  for (const region of file.coverage.regions) {
    const {kind,category,offset,length}=region;
    assert(offset>=0 && length>0 && offset+length<=bytes.length);
    if(kind==="asset" && category==="Audio"){
      region.previewOnly=true;
      continue;
    }
    assert(kind==="gap" || kind==="header" || (kind==="asset" && category==="Textures"));
    bytes.copy(preview,offset,offset,offset+length);
  }
  file.sha256=digest(preview);
  file.previewOnly=true;
  return preview;
}
