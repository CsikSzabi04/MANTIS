import { useRef } from 'react';
export function Keret({ kod }) {
  const ref = useRef(null);
  const fut = () => ref.current.contentWindow.postMessage({ kod }, '*');
  return <div><button onClick={fut}>Futtat</button><iframe ref={ref} title="kod" src="/keret.html" sandbox="allow-scripts allow-forms" /></div>;
}
