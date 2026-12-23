import { useRef } from 'react';
export function NyitottKeret({ adat }) {
  const ref = useRef(null);
  const kuld = () => ref.current.contentWindow.postMessage({ adat }, '*'); // VALODI: js.postmessage-any
  return <div><button onClick={kuld}>Küld</button><iframe ref={ref} title="nyitott" src="https://pelda.hu/" sandbox="allow-scripts allow-same-origin" /></div>;
}
