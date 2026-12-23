export const lecke = `A Java kivételkezelése, így ne csináld:
try { olvas(); } catch (Exception e) {}
app.post('/tananyag', (req, res) => mentes(req.body));
`;
export function valodi(f) { try { f(); } catch (e) {} } // VALODI: js.empty-catch
