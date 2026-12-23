// a hívó és a hívott fél közt csak a metódusnév a kapocs
function Tar(db) {
  const gy = db.collection('keret');
  this.kuszobSzerint = (kuszob, kesz) => {
    const feltetel = () => { if (kuszob) return { $where: `this.keszlet > '${kuszob}'` }; return {}; };
    gy.find(feltetel()).toArray(kesz); // RES: js.eval
  };
}
module.exports = { Tar };
