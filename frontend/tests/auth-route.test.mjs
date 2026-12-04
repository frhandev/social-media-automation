import assert from "node:assert/strict";
import test from "node:test";
import server from "../build/auth-route-tests/lib/server/session-check.js";
import guard from "../build/auth-route-tests/lib/route-guard.js";

const { selectSessionCookies, currentUserUrl, checkServerSession } = server;
const { sessionRedirect, decideClientAccess, SIGN_IN_PATH, APP_HOME_PATH, SESSION_UNAVAILABLE_PATH } = guard;
const origin = "http://127.0.0.1:5233";
const ticket = { name: "socialflow-dev", value: "sample-ticket" };
const alice = { id: "550e8400-e29b-41d4-a716-446655440000", fullName: "Alice Morgan", email: "alice@example.test", emailConfirmed: false };
const bob = { ...alice, id: "550e8400-e29b-41d4-a716-446655440001" };
const anon = { status: "anonymous" };
const unavailable = { status: "unavailable" };
const json = (value, status = 200) => new Response(JSON.stringify(value), { status, headers: { "Content-Type": "application/json; charset=utf-8" } });
const reply = (response) => async () => response;

test("missing ticket is anonymous and does not call the network", async () => {
  let calls = 0;
  assert.deepEqual(await checkServerSession([], origin, async () => { calls++; return json(alice); }), anon);
  assert.equal(calls, 0);
});
test("CSRF and other cookies do not establish a session", () => {
  assert.equal(selectSessionCookies([{name:"socialflow-csrf-dev",value:"csrf"},{name:"other",value:"abc"}]), null);
});
test("development ticket is forwarded", () => assert.equal(selectSessionCookies([ticket]), "socialflow-dev=sample-ticket"));
test("production ticket is forwarded", () => assert.equal(selectSessionCookies([{name:"__Host-socialflow",value:"opaque"}]), "__Host-socialflow=opaque"));
test("ASP.NET Core cookie chunks are forwarded", () => {
  assert.equal(selectSessionCookies([{name:"socialflow-dev",value:"chunks-2"},{name:"socialflow-devC1",value:"part1"},{name:"socialflow-devC2",value:"part2"}]), "socialflow-dev=chunks-2; socialflow-devC1=part1; socialflow-devC2=part2");
});
test("orphan chunk without root cannot establish a session", () => assert.equal(selectSessionCookies([{name:"socialflow-devC1",value:"part1"}]),null));
test("lookalike cookie names are excluded", () => {
  assert.equal(selectSessionCookies([ticket,{name:"socialflow-dev-other",value:"x"},{name:"socialflow-devC0",value:"x"},{name:"socialflow-devC1\n",value:"x"}]),"socialflow-dev=sample-ticket");
});
test("duplicate ticket cookie is rejected", () => assert.equal(selectSessionCookies([ticket,ticket]),null));
for (const value of ["", "a;b=c", "a\r\nb", "a\n", "a b", "a=b"]) {
  test(`invalid cookie characters (${JSON.stringify(value)}) are rejected`, () => assert.equal(selectSessionCookies([{...ticket,value}]),null));
}
test("configured backend origin uses fixed current-user path", () => assert.equal(currentUserUrl(origin),`${origin}/api/v1/auth/me`));
test("HTTPS and trailing slash are supported", () => assert.equal(currentUserUrl("https://backend.example.test/"),"https://backend.example.test/api/v1/auth/me"));
for (const invalid of ["file:///tmp/foo", "https://user:pass@backend.example.test", "http://backend.example.test/path", "http://backend.example.test/?x=1", "http://backend.example.test/#x", "not-a-url"]) {
  test(`invalid backend origin ${invalid} fails closed`, async () => {
    let calls=0;
    assert.throws(()=>currentUserUrl(invalid));
    assert.deepEqual(await checkServerSession([ticket],invalid,async()=>{calls++;return json(alice)}),unavailable);
    assert.equal(calls,0);
  });
}
test("valid DTO authenticates and returns only user ID",async()=>{
  let count=0;
  const result=await checkServerSession([ticket,{name:"tracking",value:"no"},{name:"socialflow-csrf-dev",value:"secret"}],origin,async(url,options)=>{
    count++;
    assert.equal(url,`${origin}/api/v1/auth/me`);
    assert.equal(options.method,"GET");
    assert.equal(options.cache,"no-store");
    assert.equal(options.redirect,"error");
    assert.equal(new Headers(options.headers).get("cookie"),"socialflow-dev=sample-ticket");
    assert.equal(new Headers(options.headers).get("accept"),"application/json");
    assert.equal(options.body,undefined);
    assert.ok(options.signal instanceof AbortSignal);
    return json({...alice,passwordHash:"not-exposed"});
  });
  assert.deepEqual(result,{status:"authenticated",userId:alice.id});
  assert.equal(count,1);
});
test("unconfirmed account remains allowed under current Identity policy",async()=>assert.deepEqual(await checkServerSession([ticket],origin,reply(json(alice))),{status:"authenticated",userId:alice.id}));
test("fake or expired cookie rejected by backend becomes anonymous",async()=>assert.deepEqual(await checkServerSession([ticket],origin,reply(json({},401))),anon));
for(const status of [400,403,404,429,500,503,302,204]) {
  test(`unexpected HTTP ${status} never grants access`,async()=>assert.deepEqual(await checkServerSession([ticket],origin,reply(new Response(null,{status}))),unavailable));
}
for(const [label,value] of [["empty object",{}],["invalid id",{...alice,id:"bad"}],["empty GUID",{...alice,id:"00000000-0000-0000-0000-000000000000"}],["blank name",{...alice,fullName:" "}],["blank email",{...alice,email:""}],["wrong boolean",{...alice,emailConfirmed:"false"}]]) {
  test(`malformed 200 DTO (${label}) fails closed`,async()=>assert.deepEqual(await checkServerSession([ticket],origin,reply(json(value))),unavailable));
}
test("invalid JSON is not authentication",async()=>assert.deepEqual(await checkServerSession([ticket],origin,reply(new Response("{bad",{headers:{"Content-Type":"application/json"}}))),unavailable));
test("HTML 200 is not authentication",async()=>assert.deepEqual(await checkServerSession([ticket],origin,reply(new Response("<html>",{headers:{"Content-Type":"text/html"}}))),unavailable));
test("network failure never exposes diagnostics",async()=>assert.deepEqual(await checkServerSession([ticket],origin,async()=>{throw new Error("secret error details")}),unavailable));
test("verification deadline aborts a stalled request even if transport ignores abort",async()=>{
  let signal;
  const result=await checkServerSession([ticket],origin,(_,options)=>{signal=options.signal;return new Promise(()=>{});},15);
  assert.equal(signal.aborted,true);
  assert.deepEqual(result,unavailable);
});
test("verification deadline also covers a stalled response body",async()=>{
  const stalled={status:200,headers:new Headers({"Content-Type":"application/json"}),json:()=>new Promise(()=>{})};
  assert.deepEqual(await checkServerSession([ticket],origin,reply(stalled),15),unavailable);
});
test("checks never reuse another user's result",async()=>{
  let count=0;
  const request=async()=>json(++count===1?alice:bob);
  const results=await Promise.all([checkServerSession([ticket],origin,request),checkServerSession([{...ticket,value:"other-ticket"}],origin,request)]);
  assert.deepEqual(results,[{status:"authenticated",userId:alice.id},{status:"authenticated",userId:bob.id}]);
});
test("anonymous server redirect is fixed to login",()=>assert.equal(sessionRedirect("anonymous"),SIGN_IN_PATH));
test("unavailable server redirect is fixed and not an auth route loop",()=>assert.equal(sessionRedirect("unavailable"),SESSION_UNAVAILABLE_PATH));
test("successful login destination is a fixed internal path",()=>assert.equal(APP_HOME_PATH,"/dashboard"));
for(const [status,decision] of [["loading","checking"],["anonymous","sign-in"],["error","retry"]]) {
  test(`client ${status} withholds protected content`,()=>assert.equal(decideClientAccess({status,user:null},alice.id),decision));
}
test("same verified identity may render",()=>assert.equal(decideClientAccess({status:"authenticated",user:alice},alice.id),"allow"));
test("changed account requires fresh server navigation",()=>assert.equal(decideClientAccess({status:"authenticated",user:bob},alice.id),"reload"));
