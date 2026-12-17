// SPDX-License-Identifier: 0BSD
// node check-oregon-itinerary.mjs [private public directory]
import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { resolve } from "node:path";
import { branchLegs, guideIndex, otherBranch, routeEnd, transferMiles } from "./public/demo/oregon-itinerary.js";

const path = resolve(process.argv[2] || "public", "demo/models/oregon-trail/catalog.json");
const catalog = JSON.parse(await readFile(path, "utf8"));
const editions = id => catalog.sources.find(source => source.id === id).editions;
const { routes } = editions("oregon-folder").find(ed => ed.id === "win95");
const milesAt = (r, id) => r.visits.find(stop => stop.stopId === id)?.miles;
const distances = {
  // South Pass, Fort Bridger, Green River, Grande Ronde, Walla Walla, The Dalles, Willamette.
  "route-0FA3": [933, 990, 1152, 1809, 1864, 1984, 2084],
  "route-0FA4": [933, undefined, 1058, 1715, 1770, 1890, 1990],
  "route-0FA5": [933, 990, 1152, 1809, undefined, 1934, 2034],
  "route-0FA6": [933, undefined, 1058, 1715, undefined, 1840, 1940],
};
assert.equal(routes.length, 4);
const book = JSON.parse(await readFile(resolve(path,"../../oregon-guidebook/index.json"),"utf8"));
const pages = [34,39,7,27,13,28,35,63,25,33,62,26,61,24,31,29,17,71];
const covered = new Set();
assert.equal(guideIndex([], routes[0].visits[4]), -1);
let checked = 0;
for (const route of routes) {
  assert.deepEqual([7, 8, 9, 14, 15, 16, 17].map(id => milesAt(route, id)), distances[route.id]);
  assert.equal(routeEnd(route), milesAt(route, 17));
  for (const visit of route.visits) {
    assert.equal(guideIndex(book.pages,visit),pages[visit.stopId],visit.label);
    covered.add(visit.stopId);
  }
  const forks = branchLegs(routes, route);
  assert.deepEqual(forks.map(f => f.id), [8,15]);
  assert.equal(route.points.length, route.maxMiles / 10 + 1);
  for (const [id, delta] of [[8, 94], [15, 50]]) {
    const other = otherBranch(routes, route, id);
    const fork = forks.find(f => f.id === id);
    assert.equal(fork.target,other);
    assert.equal(fork.via,other.visits.some(v => v.stopId === id));
    const points = fork.points;
    const first = other.points.indexOf(points[0]);
    const joinIndex = other.points.indexOf(points.at(-1));
    assert.deepEqual(other.points.slice(0,first+1),route.points.slice(0,first+1));
    assert.deepEqual(other.points.slice(joinIndex),route.points.slice(joinIndex-other.points.length));
    assert.notDeepEqual(other.points[first+1],route.points[first+1]);
    assert.notDeepEqual(other.points[joinIndex-1],route.points[route.points.length+joinIndex-other.points.length-1]);
    assert.equal(otherBranch(routes, other, id), route);
    assert.equal(Math.abs(routeEnd(route) - routeEnd(other)), delta);
    assert.equal(milesAt(other, id) === undefined, milesAt(route, id) !== undefined);
    for (const v of route.visits) {
      if (v.stopId !== id) assert.equal(transferMiles(route, other, v.miles), milesAt(other, v.stopId));
    }
    let last = -1;
    for (let mile = 0; mile <= routeEnd(route); ++mile) {
      const next = transferMiles(route, other, mile);
      assert(next >= last && next <= routeEnd(other));
      assert(Math.abs(transferMiles(other, route, next) - mile) <= 1);
      last = next;
      checked++;
    }
  }
}
for (const r of editions("oregon-win95-map-file")[0].routes) {
  assert.equal(r.visits.length, 0);
  assert.deepEqual(branchLegs(routes,r),[]);
  assert.equal(routeEnd(r), r.maxMiles);
}
assert.equal(editions("oregon-win31")[0].routes.length, 0);
assert.equal(covered.size, 18);
console.log("18 guidebook pages, eight alternate paths, four routes, two independent forks,", checked, "round trips, both map-only sources passed.");
