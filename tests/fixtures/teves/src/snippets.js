import { createClient } from '@supabase/supabase-js';
import valodi from 'hianyzo-valodi';
export const minta = [
  { title: 'Go', code: `package main

import "fmt"
` },
  { title: 'UI', code: "import Button from '@mui/material';\nimport x from 'my-dep';" },
];
export const db = createClient('https://pelda.supabase.co', valodi);
export const kuld = (t) => db.from('messages').insert({ role: 'user', content: t });
