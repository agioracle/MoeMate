// Local authentication transport fixture, not evidence of model quality. Never use real API keys.
const http=require('node:http'),fs=require('node:fs');
const result=process.argv[2],requests=[];
const first='MOEMATE_TEST_API_FIRST',second='MOEMATE_TEST_API_SECOND';
http.createServer((req,res)=>{
 if(req.method==='GET' && req.url.endsWith('/models')){res.setHeader('content-type','application/json');res.end(JSON.stringify({object:'list',data:[{id:'credential-test',object:'model',owned_by:'fixture'}]}));return;}
 let body='';req.on('data',part=>body+=part);req.on('end',()=>{
  const input=JSON.parse(body),last=input.messages?.filter(m=>m.role==='user').at(-1)?.content;
  const text=typeof last==='string'?last:JSON.stringify(last);
  const expected=text?.includes('VERIFY_SECOND')?second:text?.includes('VERIFY_FIRST')?first:null;
  const actual=req.headers.authorization||'';
  const knownSecret=actual===`Bearer ${first}`||actual===`Bearer ${second}`;
  const accepted=expected!==null && actual===`Bearer ${expected}`;
  const correct=expected!==null?accepted:!knownSecret;
  requests.push({mode:input.stream?'agent':'ordinary',marker:expected===first?'first':expected===second?'second':'forgotten',correct,accepted});fs.writeFileSync(result,JSON.stringify(requests,null,2));
  if(!accepted){res.writeHead(401,{'content-type':'application/json'});res.end(JSON.stringify({error:{message:'Fixture requires the expected synthetic key',type:'authentication_error'}}));return;}
  if(input.stream){
   res.writeHead(200,{'content-type':'text/event-stream'});
   const chunk=(delta,finish_reason)=>({id:'fixture',object:'chat.completion.chunk',created:1,model:'credential-test',choices:[{index:0,delta,finish_reason}]});
   res.write('data: '+JSON.stringify(chunk({role:'assistant',content:'READY'},null))+'\n\n');
   res.write('data: '+JSON.stringify(chunk({},'stop'))+'\n\n');res.end('data: [DONE]\n\n');
  }else{res.writeHead(200,{'content-type':'application/json'});res.end(JSON.stringify({choices:[{message:{role:'assistant',content:'READY'},finish_reason:'stop'}]}));}
 });
}).listen(14503,'127.0.0.1',()=>console.log('Credential transport fixture ready'));
