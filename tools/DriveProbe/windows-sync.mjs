import {sync} from "./library-sync.mjs";
try {
  const chunks = [];
  for await (const chunk of process.stdin) chunks.push(chunk);
  const {token,local,state,decisions} = JSON.parse(Buffer.concat(chunks).toString("utf8"));
  process.stdout.write(JSON.stringify(await sync(token,local,state,undefined,decisions)));
} catch (error) {
  if (error.detail) process.stdout.write(JSON.stringify(error.detail));
  process.exitCode = error.message === "conflict" ? 3 : error.message === "account" ? 4 : 1;
}
