import {build} from 'esbuild';
await build({entryPoints:['index.jsx'],bundle:true,minify:true,format:'iife',target:['es2020'],define:{'process.env.NODE_ENV':'"production"'},outfile:'../NTCUTrainingWeb/wwwroot/admin-acorn-ecommerce/js/ntcu-notifications.js',legalComments:'eof'});
