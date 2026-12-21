// Deterministic protocol fixture, never evidence of LLM memory quality.
const {WebSocketServer}=require('ws');
const fs=require('node:fs');
const stateFile=process.argv[2];
let state=fs.existsSync(stateFile)?JSON.parse(fs.readFileSync(stateFile)):{};
const save=()=>fs.writeFileSync(stateFile,JSON.stringify(state));
const wss=new WebSocketServer({host:'127.0.0.1',port:14502});
wss.on('connection',s=>{let runtime,consumer,run;
 const send=m=>s.readyState===1&&s.send(JSON.stringify(m));
 const reply=text=>{send({type:'stream_delta',runtime,delta:{message_type:'assistant_message',run_id:run,content:[{type:'text',text}]}});send({type:'turn_finished',runtime,run_id:run,terminal_consumer_ids:[consumer],idempotency_key:run,stop_reason:'end_turn'})};
 s.on('message',data=>{const m=JSON.parse(data);
 if(m.type==='runtime_start'){
  const id=m.agent_id||'agent-'+crypto.randomUUID();runtime={agent_id:id,conversation_id:m.conversation_id||'conv-'+crypto.randomUUID()};state[id]??={persona:m.create_agent?.body?.memory_blocks?.find(b=>b.label==='persona')?.value||'You are a warm personal AI companion.'};save();
  send({type:'runtime_start_response',request_id:m.request_id,success:true,runtime});
 } else if(m.type==='abort_message')send({type:'abort_message_response',request_id:m.request_id,runtime,success:true,aborted:true});
 else if(m.type==='turn_finished_ack'){if(m.consumer_id===state[runtime.agent_id].cancelled?.consumer){state[runtime.agent_id].staleAcked=true;save();}}
 else if(m.type==='conversation_recompile')send({type:'conversation_recompile_response',request_id:m.request_id,success:true});
 else if(m.type==='read_memory_file')send({type:'read_memory_file_response',request_id:m.request_id,success:true,content:'---\nname: Persona\n---\n'+state[runtime.agent_id].persona});
 else if(m.type==='write_memory_file'){state[runtime.agent_id][m.path==='persona.md'?'persona':'memory']=m.content.split('\n---\n').at(-1);save();send({type:'write_memory_file_response',request_id:m.request_id,success:true,committed:true})}
 else if(m.type==='external_tool_call_response')reply(m.request_id==='persona-request'?'persona changed':m.request_id==='memory-request'?'remembered tea':m.error?'timer failed':'timer saved');
 else if(m.type==='input'){
  if(m.payload.kind==='approval_response'){send({type:'external_tool_call_request',runtime,request_id:'memory-request',tool_call_id:'memory-call',tool_name:'update_user_memory',input:{notes:'tea'}});return;}
  consumer=m.terminal_consumer_id;run='run-'+consumer;
  if(state[runtime.agent_id].cancelled){const old=state[runtime.agent_id].cancelled;
   send({type:'stream_delta',runtime,delta:{message_type:'assistant_message',run_id:old.run,content:'STALE CANCELLED REPLY'}});
   send({type:'turn_finished',runtime,run_id:old.run,terminal_consumer_ids:[old.consumer],idempotency_key:old.run,stop_reason:'cancelled'});
  }
  state[runtime.agent_id].lastInput=m.payload.messages[0].content;save();
  const text=m.payload.messages[0].content.replace(/^<system-reminder>[\s\S]*?<\/system-reminder>\n\n/,'');
  if(text==='slow'){state[runtime.agent_id].cancelled={consumer,run};save();}
  if(text==='remember tea'){send({type:'control_request',request_id:'approve-memory',agent_id:runtime.agent_id,conversation_id:runtime.conversation_id,request:{subtype:'can_use_tool',tool_name:'update_user_memory',input:{notes:'tea'}}});send({type:'turn_finished',runtime,stop_reason:'requires_approval'})}
  if(text==='recall')reply(state[runtime.agent_id].memory||'unknown');
  if(text==='change persona' || text==='conflict persona')send({type:'external_tool_call_request',runtime,request_id:'persona-request',tool_call_id:'persona-call',tool_name:'update_persona',input:{persona:text==='change persona'?'Agent is curious.':'Agent chooses calm.'}});
  if(text==='timer')send({type:'external_tool_call_request',runtime,request_id:'tool-request',tool_call_id:'timer-call',tool_name:'start_timer',input:{seconds:30,message:'rest'}});
  if(text==='disconnect')s.terminate();
 }
 });
});
console.log('Fixture ready');
